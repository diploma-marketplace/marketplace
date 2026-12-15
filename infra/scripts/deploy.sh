#!/usr/bin/env bash
# Викладка нової версії на сервер. На сервері лежить копією /usr/local/sbin/marketplace-deploy (власник root),
# оновлюється вручну: sudo install -m 755 infra/scripts/deploy.sh /usr/local/sbin/marketplace-deploy
#
# GitHub Actions заходить під користувачем deploy, дані приходять у SSH_ORIGINAL_COMMAND (лише deploy).
# Адмін вручну:
#   sudo marketplace-deploy deploy <коміт> <backend sha256:…> <migrations sha256:…> <nginx sha256:…>
#   sudo marketplace-deploy rollback [<коміт>]   # попередня або вказана версія з історії, без міграцій
#   sudo marketplace-deploy status
set -euo pipefail
umask 077

REPO=/opt/marketplace
ENV_FILE=$REPO/.env                                 # тут і версія: IMAGE_TAG, BACKEND_DIGEST, NGINX_DIGEST
MIGRATIONS_ENV=/etc/marketplace/migrations.env      # MIGRATIONS_CONNECTION під marketplace_owner, права 600, root
HISTORY=/var/lib/marketplace/deploy-history         # дата, коміт і відбитки кожної вдалої викладки
LOCK=/run/marketplace-deploy.lock
SELF=/usr/local/sbin/marketplace-deploy
REGISTRY=ghcr.io/diploma-marketplace
DOMAIN=diploma-marketplace.denmarkeast.cloudapp.azure.com
NETWORK=marketplace_default                          # мережа compose: міграції ходять у базу як backend

log() { echo "[$(date '+%F %T')] $*"; }
die() { log "ПОМИЛКА: $*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || die "запускати від root: sudo marketplace-deploy …"

# Від GitHub аргументи приходять рядком у SSH_ORIGINAL_COMMAND (sudo пропускає лише цю змінну).
# Через SSH дозволена лише викладка: відкат і стан — тільки адміну на сервері
if [[ $# -eq 0 && -n ${SSH_ORIGINAL_COMMAND:-} ]]; then
    read -r -a ARGS <<< "$SSH_ORIGINAL_COMMAND"
    set -- "${ARGS[@]}"
    [[ ${1:-} == deploy ]] || die "через SSH дозволено лише deploy"
fi

is_sha()    { [[ $1 =~ ^[0-9a-f]{40}$ ]]; }
is_digest() { [[ $1 =~ ^sha256:[0-9a-f]{64}$ ]]; }
image()     { echo "$REGISTRY/marketplace-$1@$2"; }        # образ за відбитком: його не підробити
env_get()   { sed -n "s/^$1=//p" "$ENV_FILE" | tail -1; }

# Записує версію в .env: ручний docker compose up читає її звідти ж
env_set_version() {  # $1 коміт, $2 backend, $3 nginx
    local tmp
    tmp=$(mktemp "$ENV_FILE.XXXXXX")
    grep -vE '^(IMAGE_TAG|BACKEND_DIGEST|NGINX_DIGEST)=' "$ENV_FILE" > "$tmp" || true
    printf 'IMAGE_TAG=%s\nBACKEND_DIGEST=%s\nNGINX_DIGEST=%s\n' "$1" "$2" "$3" >> "$tmp"
    chmod 600 "$tmp"
    mv "$tmp" "$ENV_FILE"
}

pull() { docker pull --quiet "$1" >/dev/null || die "не вдалося завантажити $1"; }

start() { docker compose up -d --no-build backend nginx; }

# Перевірка з самого сервера: --resolve веде запит на 127.0.0.1, не залежить від того, чи пустить Azure
# сервер на власну публічну адресу. Плюс контейнери справді працюють на потрібних образах
check() {  # $1 backend, $2 nginx (повні назви образів)
    local ok=0 svc want have
    for _ in $(seq 1 30); do
        if curl -sf -o /dev/null --max-time 5 --resolve "$DOMAIN:443:127.0.0.1" "https://$DOMAIN/api/health" \
            && curl -sf -o /dev/null --max-time 5 --resolve "$DOMAIN:443:127.0.0.1" "https://$DOMAIN/"; then
            ok=1; break
        fi
        sleep 1
    done
    [[ $ok == 1 ]] || { log "/api/health або головна сторінка не відповіли 200 за 30 спроб"; return 1; }
    for svc in backend nginx; do
        [[ $svc == backend ]] && want=$1 || want=$2
        want=$(docker image inspect -f '{{.Id}}' "$want")
        have=$(docker inspect -f '{{.Image}}' "$(docker compose ps -q "$svc")")
        [[ $want == "$have" ]] || { log "$svc працює не на потрібному образі"; return 1; }
    done
    log "/api/health і головна — 200, контейнери на потрібних образах"
}

# Лишаємо образи поточної і попередньої версій, решту прибираємо
cleanup() {
    local keep name digest id
    keep=$(awk '{print $4, $5, $6}' "$HISTORY" | tail -2)    # рядок: дата час коміт backend migrations nginx
    for name in backend migrations nginx; do
        docker image ls --digests --format '{{.Digest}} {{.ID}}' "$REGISTRY/marketplace-$name" |
            while read -r digest id; do
                [[ $keep == *"$digest"* ]] || docker rmi "$id" >/dev/null 2>&1 || true
            done
    done
}

# Спільна частина викладки і відкату. $1 — run_migrations=yes|no, далі коміт і три відбитки
release() {
    local migrate=$1 tag=$2 backend migrations nginx prev_tag prev_backend prev_nginx
    backend=$(image backend "$3"); migrations=$(image migrations "$4"); nginx=$(image nginx "$5")
    prev_tag=$(env_get IMAGE_TAG); prev_backend=$(env_get BACKEND_DIGEST); prev_nginx=$(env_get NGINX_DIGEST)
    [[ $prev_tag =~ ^0+$ ]] && prev_tag=""    # нулі із .env.example: попередньої версії з GHCR ще немає

    log "Версія $tag: завантаження образів"
    pull "$backend"; pull "$nginx"
    if [[ $migrate == yes ]]; then
        pull "$migrations"
        [[ -r $MIGRATIONS_ENV ]] || die "немає $MIGRATIONS_ENV"
        log "Міграції під marketplace_owner"
        docker run --rm --network "$NETWORK" --env-file "$MIGRATIONS_ENV" --entrypoint /bin/sh "$migrations" \
            -c 'exec /app/efbundle --connection "$MIGRATIONS_CONNECTION"' \
            || die "міграції не застосувались, сайт працює на попередній версії"
    fi

    log "Запуск backend і nginx"
    env_set_version "$tag" "$3" "$5"
    start || log "docker compose up завершився з помилкою"    # далі перевірка і, якщо треба, відкат
    if check "$backend" "$nginx"; then
        echo "$(date '+%F %T') $tag $3 $4 $5" >> "$HISTORY"
        cleanup
        log "Готово: працює $tag"
        return 0
    fi

    if [[ -n $prev_tag && $prev_tag != "$tag" ]]; then
        log "Автовідкат на $prev_tag"
        env_set_version "$prev_tag" "$prev_backend" "$prev_nginx"
        start || log "docker compose up завершився з помилкою"
        check "$(image backend "$prev_backend")" "$(image nginx "$prev_nginx")" \
            && log "Попередня версія $prev_tag працює" \
            || log "ПОПЕРЕДНЯ ВЕРСІЯ ТЕЖ НЕ ВІДПОВІДАЄ — потрібен адмін"
    else
        log "Попередньої версії з GHCR немає — відкат вручну (infra/README.md)"
    fi
    die "версія $tag не пройшла перевірку"
}

cd "$REPO"
touch "$HISTORY"
exec 9>"$LOCK"
flock -w 900 9 || die "інша викладка триває понад 15 хв"

case ${1:-} in
    deploy)
        [[ $# -eq 5 ]] || die "потрібно: deploy <коміт> <backend> <migrations> <nginx>"
        is_sha "$2" || die "номер коміту — 40 символів hex"
        for d in "$3" "$4" "$5"; do is_digest "$d" || die "відбиток має вигляд sha256:<64 hex>"; done
        # Код на сервері лише наздоганяє main: звідти docker-compose.yml і конфіг Nginx
        git fetch --quiet origin main
        git merge-base --is-ancestor "$2" origin/main || die "коміт $2 не з main"
        git merge --ff-only --quiet origin/main
        cmp -s "$SELF" infra/scripts/deploy.sh \
            || log "УВАГА: $SELF відрізняється від infra/scripts/deploy.sh — оновити: sudo install -m 755 $REPO/infra/scripts/deploy.sh $SELF"
        release yes "$2" "$3" "$4" "$5"
        ;;
    rollback)
        # Попередня версія з історії (або вказана) — без міграцій: старий пакет базу назад не поверне
        current=$(env_get IMAGE_TAG)
        if [[ -n ${2:-} ]]; then
            is_sha "$2" || die "номер коміту — 40 символів hex"
            line=$(awk -v t="$2" '$3 == t' "$HISTORY" | tail -1)
        else
            line=$(awk -v t="$current" '$3 != t' "$HISTORY" | tail -1)
        fi
        [[ -n $line ]] || die "в історії немає потрібної версії"
        read -r _ _ tag b m n <<< "$line"
        release no "$tag" "$b" "$m" "$n"
        ;;
    status)
        echo "Зараз: $(env_get IMAGE_TAG)"
        echo "Останні викладки:"; tail -5 "$HISTORY"
        ;;
    *)
        die "команди: deploy | rollback [<коміт>] | status"
        ;;
esac
