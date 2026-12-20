#!/usr/bin/env bash
# Перевірка образу сайту і конфігу Nginx: образ збирається з frontend/Dockerfile, як на сервері (Node як у .nvmrc),
# тимчасовий самопідписаний сертифікат, nginx -t без попереджень і справжні відповіді сайту
# (редірект, Let's Encrypt, HTTPS, зібрана сторінка і її JS, заголовки, /api/ → backend, фото товарів).
# Замість справжнього backend — підставний (той самий образ nginx), він повертає, що до нього дійшло.
# Запуск з кореня репозиторію (потрібен Docker): bash infra/ci/test-nginx.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

DOMAIN=diploma-marketplace.denmarkeast.cloudapp.azure.com
IMAGE=marketplace-web:ci
NAME=ci-nginx-$$
STUB=ci-nginx-backend-$$
NET=ci-nginx-net-$$
HTTP=18080
HTTPS=18443
TMP=$(mktemp -d)
FAILED=0

cleanup() {
    docker rm -f "$NAME" "$STUB" >/dev/null 2>&1 || true
    docker network rm "$NET" >/dev/null 2>&1 || true
    docker rmi "$IMAGE-nomocks" >/dev/null 2>&1 || true
    rm -rf "$TMP"
}
trap cleanup EXIT

ok()   { echo "  ✓ $1"; }
fail() { echo "  ✗ $1"; FAILED=1; }

echo "1. Образ сайту (frontend/Dockerfile)"
# Node у Dockerfile має збігатися з .nvmrc: інакше на сервері збирається не тим Node, що в програмістів і в CI
NVMRC=$(tr -d '[:space:]' < frontend/.nvmrc)
NVMRC=${NVMRC#v}
NODE=$(sed -n 's/^FROM node:\([^ ]*\).*/\1/p' frontend/Dockerfile)
NODE=${NODE%%-*}                               # 26.13.1-alpine → 26.13.1
if [[ -n $NODE && ( $NODE == "$NVMRC" || $NODE == "$NVMRC".* ) ]]; then
    ok "Node $NODE відповідає frontend/.nvmrc ($NVMRC)"
else
    fail "Node у frontend/Dockerfile: '${NODE}', у frontend/.nvmrc: '$NVMRC' — має бути однаково"
fi
if OUT=$(docker build -q -t "$IMAGE" --build-arg VITE_USE_MOCKS=true frontend 2>&1); then
    ok "зібрано"
else
    echo "$OUT" | tail -40; fail "образ сайту не зібрався"
    echo "РЕЗУЛЬТАТ: є помилки"; exit 1
fi
# Перемикач моків доходить до Vite: при VITE_USE_MOCKS=false у збірку потрапляє справжній запит списку товарів
# (/products?…), а з моками Vite його викидає. Перевіряємо лише цей бік: він ловить, якщо змінна не дійшла
# JS спершу в змінну: grep -q у конвеєрі виходить на першому збігу, і через pipefail падав би сам cat
NOMOCKS_JS=$(docker build -q -t "$IMAGE-nomocks" --build-arg VITE_USE_MOCKS=false frontend >/dev/null 2>&1 \
    && docker run --rm "$IMAGE-nomocks" sh -c 'cat /usr/share/nginx/html/assets/*.js' || true)
if [[ $NOMOCKS_JS == *'/products?'* ]]; then
    ok "VITE_USE_MOCKS=false вимикає моки (у збірці справжні запити до API)"
else
    fail "VITE_USE_MOCKS=false не дійшло до збірки: сайт лишиться на моках"
fi

# Тимчасовий сертифікат там, де nginx чекає справжній від Let's Encrypt
mkdir -p "$TMP/letsencrypt/live/$DOMAIN"
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj "/CN=$DOMAIN" \
    -keyout "$TMP/letsencrypt/live/$DOMAIN/privkey.pem" \
    -out "$TMP/letsencrypt/live/$DOMAIN/fullchain.pem" 2>/dev/null
chmod -R a+rX "$TMP/letsencrypt"

# Фото товару, як його зберігає backend, і підставний backend
mkdir -p "$TMP/uploads/products"
printf '\x89PNG\r\n\x1a\nci-test' > "$TMP/uploads/products/ci-test.png"
cat > "$TMP/stub.conf" <<'EOF'
server {
    listen 8080;
    client_max_body_size 0;
    location / {
        default_type application/json;
        return 200 '{"uri":"$request_uri","proto":"$http_x_forwarded_proto","for":"$http_x_forwarded_for","host":"$host"}';
    }
}
EOF
chmod -R a+rX "$TMP/uploads" "$TMP/stub.conf"

VOLUMES=(
    -v "$PWD/infra/nginx/conf.d:/etc/nginx/conf.d:ro"
    -v "$TMP/letsencrypt:/etc/letsencrypt:ro"
    -v "$TMP/uploads:/usr/share/nginx/uploads:ro"
)

echo "2. nginx -t"
if OUT=$(docker run --rm "${VOLUMES[@]}" "$IMAGE" nginx -t 2>&1); then
    if grep -q '\[warn\]' <<<"$OUT"; then
        echo "$OUT"; fail "nginx -t пройшов, але з попередженнями"
    else
        ok "синтаксис без помилок і попереджень"
    fi
else
    echo "$OUT"; fail "nginx -t: помилка в конфігу"
    exit 1
fi

echo "3. Відповіді сайту"
# Як на сервері: окрема мережа Docker (у ній працює DNS 127.0.0.11), backend поки не запущений
docker network create "$NET" >/dev/null
docker run -d --name "$NAME" --network "$NET" -p "127.0.0.1:$HTTP:80" -p "127.0.0.1:$HTTPS:443" "${VOLUMES[@]}" "$IMAGE" >/dev/null
for _ in $(seq 1 20); do
    curl -s -o /dev/null "http://127.0.0.1:$HTTP/" && break
    sleep 0.5
done

RES=(--noproxy '*' --resolve "$DOMAIN:$HTTP:127.0.0.1" --resolve "$DOMAIN:$HTTPS:127.0.0.1")

# HTTP → HTTPS
CODE=$(curl -s -o /dev/null -w '%{http_code}' "${RES[@]}" "http://$DOMAIN:$HTTP/" || true)
LOC=$(curl -s -o /dev/null -w '%{redirect_url}' "${RES[@]}" "http://$DOMAIN:$HTTP/" || true)
[[ $CODE == 301 && $LOC == https://$DOMAIN* ]] && ok "HTTP → HTTPS (301)" || fail "HTTP → HTTPS: код $CODE, куди: $LOC"

# Шлях Let's Encrypt без редіректу (інакше сертифікат не продовжиться)
CODE=$(curl -s -o /dev/null -w '%{http_code}' "${RES[@]}" "http://$DOMAIN:$HTTP/.well-known/acme-challenge/ci-test" || true)
[[ $CODE == 404 ]] && ok "шлях Let's Encrypt без редіректу (404)" || fail "шлях Let's Encrypt: код $CODE, очікувався 404"

# HTTPS віддає сторінку зі збірки frontend, а не заглушку
CODE=$(curl -sk -o /dev/null -w '%{http_code}' "${RES[@]}" "https://$DOMAIN:$HTTPS/" || true)
PAGE=$(curl -sk "${RES[@]}" "https://$DOMAIN:$HTTPS/" || true)
[[ $CODE == 200 && $PAGE == *'id="root"'* ]] && ok "HTTPS віддає зібрану сторінку (200)" || fail "HTTPS: код $CODE, немає зібраної сторінки"

# JS зі збірки: 200 і тип javascript (з іншим типом браузер скрипт не запустить, сторінка буде порожня)
JS=$(grep -o '/assets/[^"]*\.js' <<<"$PAGE" | head -1 || true)
if [[ -n $JS ]]; then
    CODE=$(curl -sk -o /dev/null -w '%{http_code} %{content_type}' "${RES[@]}" "https://$DOMAIN:$HTTPS$JS" || true)
    [[ $CODE == 200*javascript* ]] && ok "JS зібраного сайту (200, javascript)" || fail "JS $JS: $CODE"
else
    fail "у сторінці немає посилання на /assets/*.js"
fi

# Стиснення і кеш JS; файлу, якого немає в збірці, — 404, а не index.html
if [[ -n $JS ]]; then
    ENC=$(curl -sk -o /dev/null -D - -H 'Accept-Encoding: gzip' "${RES[@]}" "https://$DOMAIN:$HTTPS$JS" | tr -d '\r' || true)
    grep -qi '^content-encoding: gzip' <<<"$ENC" && ok "JS стискається (gzip)" || fail "JS без gzip"
    grep -qi '^cache-control: max-age=31536000' <<<"$ENC" && ok "JS кешується на рік" || fail "JS без кешу на рік"
    grep -qi '^content-security-policy:' <<<"$ENC" && ok "заголовки безпеки і на файлах збірки" || fail "на файлах збірки немає заголовків безпеки"
fi
CODE=$(curl -sk -o /dev/null -w '%{http_code}' "${RES[@]}" "https://$DOMAIN:$HTTPS/assets/ci-test.js" || true)
[[ $CODE == 404 ]] && ok "неіснуючий файл збірки → 404" || fail "неіснуючий файл збірки: код $CODE, очікувався 404"
# index.html не кешується: після викладки браузер одразу бере нову версію (і на сторінках React, вони теж index.html)
for P in / /catalog/ci-test; do
    CC=$(curl -skI "${RES[@]}" "https://$DOMAIN:$HTTPS$P" | tr -d '\r' | grep -i '^cache-control:' || true)
    [[ ${CC,,} == *no-cache* ]] && ok "$P не кешується (no-cache)" || fail "$P: ${CC:-немає Cache-Control}"
done

# Backend не запущений: Nginx працює, сайт відкривається, /api/ — 502, а не index.html
CODE=$(curl -sk -o /dev/null -w '%{http_code}' "${RES[@]}" "https://$DOMAIN:$HTTPS/api/auth/me" || true)
[[ $CODE == 502 ]] && ok "без backend сайт працює, /api/ → 502" || fail "/api/ без backend: код $CODE, очікувався 502"

# Запускаємо підставний backend; Nginx знаходить його без перезапуску (не довше ніж за 10 с)
docker run -d --name "$STUB" --network "$NET" --network-alias backend \
    -v "$TMP/stub.conf:/etc/nginx/conf.d/default.conf:ro" "$IMAGE" >/dev/null
API=""
for _ in $(seq 1 30); do
    API=$(curl -sk -H 'X-Forwarded-For: 6.6.6.6' "${RES[@]}" "https://$DOMAIN:$HTTPS/api/auth/me?ci=1" || true)
    [[ $API == *'"uri"'* ]] && break
    sleep 0.5
done
[[ $API == *'"uri":"/api/auth/me?ci=1"'* ]] && ok "/api/ → backend, адреса без змін" || fail "/api/ не дійшов до backend: $API"
[[ $API == *'"proto":"https"'* ]] && ok "X-Forwarded-Proto: https" || fail "X-Forwarded-Proto: $API"
[[ $API == *'"host":"'$DOMAIN'"'* ]] && ok "backend бачить справжній домен (Host)" || fail "Host: $API"
FOR=$(sed -n 's/.*"for":"\([^"]*\)".*/\1/p' <<<"$API")
[[ -n $FOR && $FOR != *6.6.6.6* ]] && ok "X-Forwarded-For підробити не можна ($FOR)" || fail "X-Forwarded-For: '$FOR'"

# Завантаження фото до 28 МБ (backend приймає до 5 МБ за файл, кілька файлів разом)
head -c $((20 * 1024 * 1024)) /dev/zero > "$TMP/big.bin"
CODE=$(curl -sk -o /dev/null -w '%{http_code}' -X POST --data-binary "@$TMP/big.bin" "${RES[@]}" "https://$DOMAIN:$HTTPS/api/products/images" || true)
[[ $CODE == 200 ]] && ok "запит на 20 МБ проходить до backend" || fail "запит на 20 МБ: код $CODE"

# Фото товарів Nginx віддає з папки, яку заповнює backend
UP=$(curl -sk -o /dev/null -D - "${RES[@]}" "https://$DOMAIN:$HTTPS/uploads/products/ci-test.png" | tr -d '\r' || true)
grep -q '^HTTP/[0-9.]* 200' <<<"$UP" && grep -qi '^content-type: image/png' <<<"$UP" \
    && ok "фото товару (200, image/png)" || fail "фото товару: $(head -1 <<<"$UP")"
grep -qi '^content-security-policy:' <<<"$UP" && ok "заголовки безпеки і на фото" || fail "на фото немає заголовків безпеки"
CODE=$(curl -sk -o /dev/null -w '%{http_code}' "${RES[@]}" "https://$DOMAIN:$HTTPS/uploads/products/nope.png" || true)
[[ $CODE == 404 ]] && ok "неіснуюче фото → 404" || fail "неіснуюче фото: код $CODE, очікувався 404"

# Swagger backend живе поза /api/ (/swagger), Nginx його не проксує: там має бути сторінка React, а не Swagger
SW=$(curl -sk "${RES[@]}" "https://$DOMAIN:$HTTPS/swagger" || true)
[[ $SW == *'id="root"'* && $SW != *swagger-ui* ]] && ok "/swagger назовні закритий (сторінка React)" || fail "/swagger віддає щось, крім сторінки React"
CT=$(curl -sk -o /dev/null -w '%{content_type}' "${RES[@]}" "https://$DOMAIN:$HTTPS/swagger/v1/swagger.json" || true)
[[ $CT != *json* ]] && ok "опис API (swagger.json) назовні закритий" || fail "swagger.json віддається назовні: $CT"

# Будь-яка адреса React → index.html (try_files)
CODE=$(curl -sk -o /dev/null -w '%{http_code}' "${RES[@]}" "https://$DOMAIN:$HTTPS/catalog/ci-test" || true)
[[ $CODE == 200 ]] && ok "маршрути React (try_files)" || fail "маршрути React: код $CODE"

# HTTP/2
VER=$(curl -sk --http2 -o /dev/null -w '%{http_version}' "${RES[@]}" "https://$DOMAIN:$HTTPS/" || true)
[[ $VER == 2 ]] && ok "HTTP/2" || fail "HTTP/2: версія $VER"

# Заголовки безпеки і прихована версія nginx
HEADERS=$(curl -skI "${RES[@]}" "https://$DOMAIN:$HTTPS/" | tr -d '\r' || true)
for H in Strict-Transport-Security Content-Security-Policy X-Frame-Options X-Content-Type-Options Referrer-Policy Permissions-Policy; do
    grep -qi "^$H:" <<<"$HEADERS" && ok "заголовок $H" || fail "немає заголовка $H"
done
SERVER=$(grep -i '^server:' <<<"$HEADERS" | cut -d' ' -f2- || true)
[[ $SERVER == nginx ]] && ok "версія nginx прихована" || fail "заголовок Server: $SERVER"

if [[ $FAILED != 0 ]]; then
    echo "Логи nginx:"; docker logs "$NAME" 2>&1 | tail -20
    echo "РЕЗУЛЬТАТ: є помилки"; exit 1
fi
echo "РЕЗУЛЬТАТ: усе ок"
