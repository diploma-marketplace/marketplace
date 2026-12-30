#!/usr/bin/env bash
# Моніторинг зсередини сервера: перевіряє сайт, контейнери, диск, пам'ять і сертифікат
# та надсилає сигнал у Healthchecks.io. Той пише в Telegram, якщо є проблема або сигнал не прийшов.
# Запускає таймер systemd раз на 10 хвилин.
set -uo pipefail                 # без -e: одна невдала перевірка не зупиняє інші
cd "$(dirname "$0")/../.." || exit 1    # корінь репозиторію, де docker-compose.yml

DOMAIN=diploma-marketplace.denmarkeast.cloudapp.azure.com
CONFIG=/etc/marketplace/monitoring.env    # адреси для сигналів HC_SERVER і HC_DISK, права 600, root
DISK_MAX=${DISK_MAX:-80}                  # тривога, якщо диск зайнятий більше, %
MEM_MIN=${MEM_MIN:-10}                    # тривога, якщо вільної пам'яті менше, %
CERT_MIN=${CERT_MIN:-20}                  # тривога, якщо сертифікату лишилось менше, днів (certbot продовжує за 30)
TRIES=4                                   # проблема має протриматися всі спроби (близько хвилини),
PAUSE=20                                  # щоб перезапуск під час викладки не здіймав тривогу

# shellcheck disable=SC1090
. "$CONFIG" || exit 1
: "${HC_SERVER:?немає в $CONFIG}" "${HC_DISK:?немає в $CONFIG}"

# Як у deploy.sh: --resolve веде запит на сам сервер, але через справжній HTTPS
page() { curl -sf -o /dev/null --max-time 10 --resolve "$DOMAIN:443:127.0.0.1" "https://$DOMAIN$1"; }

check_server() {
    local state
    info="сайт, backend, база і Redis працюють"
    page /           || problems+=("головна сторінка не відкривається")
    page /api/health || problems+=("/api/health не відповідає (backend або база)")
    state=$(timeout 20 docker compose ps --format '{{.Service}} {{.State}} {{.Health}}' 2>/dev/null)
    grep -q '^nginx running'         <<<"$state" || problems+=("контейнер nginx не працює")
    grep -q '^backend running'       <<<"$state" || problems+=("контейнер backend не працює")
    grep -q '^redis running healthy' <<<"$state" || problems+=("контейнер redis не працює")
}

check_disk() {
    local disk mem end days
    disk=$(df --output=pcent / | tr -dc '0-9')
    mem=$(awk '/^MemTotal/ {t=$2} /^MemAvailable/ {a=$2} END {printf "%d", a * 100 / t}' /proc/meminfo)
    info="диск ${disk}%, вільної пам'яті ${mem}%"
    (( disk <= DISK_MAX )) || problems+=("диск ${disk}%")
    (( mem >= MEM_MIN ))   || problems+=("вільної пам'яті ${mem}%")

    # Сертифікат беремо в працюючого Nginx, а не з файлу: видно, якщо Nginx віддає старий
    end=$(timeout 10 openssl s_client -connect 127.0.0.1:443 -servername "$DOMAIN" </dev/null 2>/dev/null |
        openssl x509 -noout -enddate 2>/dev/null | cut -d= -f2)
    if [[ -n $end ]]; then
        days=$(( ($(date -d "$end" +%s) - $(date +%s)) / 86400 ))
        info+=", сертифікат ще ${days} дн."
        (( days >= CERT_MIN )) || problems+=("сертифікату лишилось ${days} дн.")
    else
        info+=", сертифікат не прочитано"    # Nginx не відповідає: про це скаже перша перевірка
    fi
}

# report <перевірка> <адреса>: повторює перевірку, поки є проблема, і надсилає підсумок
report() {
    local try text problems info
    for (( try = 1; try <= TRIES; try++ )); do
        problems=()
        "$1"
        (( ${#problems[@]} )) || break
        (( try == TRIES )) || sleep "$PAUSE"
    done
    if (( ${#problems[@]} )); then
        text=$(printf '%s; ' "${problems[@]}")
        text=${text%; }
        send "$2/fail" "$text"
    else
        send "$2" "$info"
    fi
}

send() {
    echo "$2"        # у журнал: journalctl -u check-server
    curl -fsS -o /dev/null --max-time 10 --retry 3 --data-raw "$2" "$1"
}

status=0
report check_disk "$HC_DISK"     || status=1    # спершу швидка перевірка
report check_server "$HC_SERVER" || status=1
exit "$status"
