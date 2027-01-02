#!/usr/bin/env bash
# Нічний бекап у сховище Azure: копія бази (pg_dump) і нові фото. Запускає таймер systemd щоночі.
# Ключа від сховища на сервері немає: Azure сам видає серверу тимчасову перепустку (managed identity).
# Перепустка дозволяє лише додавати нові файли. Прочитати, змінити чи видалити копії з сервера не можна.
# Старі копії бази і пробні файли видаляє правило Azure (30 днів), фото лишаються назавжди.
set -uo pipefail                 # без -e: якщо не вдалася база, фото все одно копіюємо, і навпаки
umask 077
export LC_ALL=C

STORAGE=stmarketplacebackup                             # сховище в групі rg-marketplace-backup
UPLOADS=/var/lib/marketplace/uploads
DIR=/var/lib/marketplace/backup
DUMP=$DIR/marketplace.dump                              # остання копія бази
SENT=$DIR/photos-sent                                   # список відправлених фото: читати сховище сервер не може
MIGRATIONS_ENV=/etc/marketplace/migrations.env          # рядок підключення marketplace_owner: таблиці належать йому
CONFIG=/etc/marketplace/monitoring.env                  # HC_BACKUP — адреса перевірки «Бекап» у Healthchecks.io
NOW=$(date +%F-%H%M%S)

# shellcheck disable=SC1090
. "$CONFIG" || exit 1
: "${HC_BACKUP:?немає в $CONFIG}"

mkdir -p "$DIR" && touch "$SENT" || exit 1
exec 9>"$DIR/lock"
flock -n 9 || { echo "бекап уже виконується"; exit 1; }

problems=(); info=()

get_token() {
    TOKEN=$(curl -fsS --max-time 20 --retry 3 -H Metadata:true \
        'http://169.254.169.254/metadata/identity/oauth2/token?api-version=2018-02-01&resource=https%3A%2F%2Fstorage.azure.com%2F' |
        sed -n 's/.*"access_token" *: *"\([^"]*\)".*/\1/p')
    [[ -n $TOKEN ]]
}

# put <файл> <контейнер/ім'я> — друкує код відповіді Azure: 201 — новий файл прийнято.
# Перепустку передаємо не в аргументах: їх видно у списку процесів
put() {
    curl -sS -o "$DIR/azure-reply" -w '%{http_code}' --max-time 900 --retry 3 -T "$1" \
        -H @<(printf 'Authorization: Bearer %s\n' "$TOKEN") \
        -H 'x-ms-version: 2021-08-06' -H 'x-ms-blob-type: BlockBlob' -H 'If-None-Match: *' \
        "https://$STORAGE.blob.core.windows.net/$2"
}

backup_db() {
    local conn tables code
    conn=$(sed -n 's/^MIGRATIONS_CONNECTION=//p' "$MIGRATIONS_ENV")
    field() { tr ';' '\n' <<<"$conn" | sed -n "s/^$1=//p" | sed "s/^[\"']//; s/[\"']\$//"; }    # значення може бути в лапках
    PGHOST=$(field Host) PGPORT=$(field Port) PGDATABASE=$(field Database) PGUSER=$(field Username) \
        PGPASSWORD=$(field Password) PGSSLMODE=verify-full PGSSLROOTCERT=system PGGSSENCMODE=disable \
        pg_dump --format=custom --no-password --file="$DUMP.new" ||
        { problems+=("база: pg_dump завершився з помилкою"); return; }

    # Читаємо копію цілком, а не лише зміст: обрізаний файл інакше не помітити
    pg_restore --file=/dev/null "$DUMP.new" || { problems+=("база: копія не читається"); return; }
    tables=$(pg_restore --list "$DUMP.new" | grep -c ' TABLE DATA ')
    (( tables > 0 )) || { problems+=("база: у копії немає таблиць"); return; }
    mv "$DUMP.new" "$DUMP"

    code=$(put "$DUMP" "database/marketplace-$NOW.dump")
    [[ $code == 201 ]] || { problems+=("база: Azure не прийняв копію (код $code)"); return; }
    info+=("база: таблиць $tables, $(du -h "$DUMP" | cut -f1)")
}

backup_photos() {
    local code name new=0
    [[ -d $UPLOADS ]] || { problems+=("фото: немає папки $UPLOADS"); return; }
    # Пробний файл доводить, що права є. Тоді відмова на старому фото означає «вже у сховищі», а не «немає прав»
    echo "$NOW" > "$DIR/check"
    code=$(put "$DIR/check" "uploads/check-$NOW")
    [[ $code == 201 ]] || { problems+=("фото: Azure не прийняв пробний файл (код $code)"); return; }

    # Лише файли, старші за 10 хвилин: недописане фото пішло б обрізаним, а замінити його вже не можна
    while IFS= read -r name; do
        code=$(put "$UPLOADS/$name" "uploads/$name")
        case $code in
            201)         echo "$name" >> "$SENT"; (( ++new )) ;;
            403|409|412) echo "$name" >> "$SENT" ;;      # уже у сховищі: буває, якщо список втрачено (новий сервер)
            *)           problems+=("фото: $name не відправлено (код $code)"); return ;;
        esac
    done < <(comm -23 <(find "$UPLOADS" -type f -mmin +10 -printf '%P\n' | sort) <(sort -u "$SENT"))
    info+=("фото: нових $new, усього $(sort -u "$SENT" | wc -l)")
}

if get_token; then
    backup_db          # спершу база, потім фото: тоді в кожного товару з копії бази є і його фото
    backup_photos
else
    problems+=("Azure не видав перепустку")
fi

# Про успіх — лише якщо Azure прийняв і базу, і фото
if (( ${#problems[@]} )); then text=$(printf '%s; ' "${problems[@]}"); url=$HC_BACKUP/fail
else                           text=$(printf '%s; ' "${info[@]}");     url=$HC_BACKUP; fi
text=${text%; }
echo "$text"           # у журнал: journalctl -u backup
curl -fsS -o /dev/null --max-time 10 --retry 3 --data-raw "$text" "$url" || exit 1
(( ${#problems[@]} == 0 ))
