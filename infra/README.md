# Інфраструктура

Сервер: Azure VM `vm-marketplace` (Ubuntu 24.04, Docker), адреса
`diploma-marketplace.denmarkeast.cloudapp.azure.com`. Репозиторій на сервері лежить у `/opt/marketplace`.

## Перший запуск на чистому сервері

Порядок важливий: Nginx не стартує без сертифіката, тому перший сертифікат
отримуємо certbot-ом у режимі `--standalone` (він сам тимчасово слухає порт 80), **до** запуску Nginx.

```bash
# 1. Репозиторій
sudo git clone https://github.com/diploma-marketplace/marketplace.git /opt/marketplace
cd /opt/marketplace

# 2. Захист сервера: firewall UFW (відкриті 22, 80, 443) і fail2ban
sudo bash infra/scripts/harden.sh

# 3. Перший сертифікат (Nginx ще не запущений, порт 80 вільний)
sudo docker compose run --rm -p 80:80 certbot certonly --standalone \
  -d diploma-marketplace.denmarkeast.cloudapp.azure.com \
  --register-unsafely-without-email --agree-tos

# 4. Запуск сайту (перший раз збирає образ сайту з frontend/Dockerfile, кілька хвилин)
sudo docker compose up -d --build

# 5. Автопродовження сертифіката (таймер systemd)
sudo cp infra/systemd/cert-renew.service infra/systemd/cert-renew.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now cert-renew.timer
```

`--agree-tos` — згода з угодою Let's Encrypt. Email не вказуємо: Let's Encrypt більше не надсилає листи про закінчення сертифіката, продовження автоматичне.

## Перевірка

```bash
curl -I http://diploma-marketplace.denmarkeast.cloudapp.azure.com    # 301 → https
curl -I https://diploma-marketplace.denmarkeast.cloudapp.azure.com   # 200
systemctl list-timers cert-renew.timer                               # коли наступний запуск
sudo /opt/marketplace/infra/scripts/renew-cert.sh                    # ручне продовження
```

## Якщо сертифікат втрачено (переїзд, новий сервер)

`sudo docker compose down`, далі кроки 3–5. На новому сервері — усі кроки з першого.

## Автоперевірка (CI)

На кожен PR у `main` GitHub Actions ([.github/workflows/infra.yml](../.github/workflows/infra.yml)) перевіряє:

- синтаксис Docker Compose (сервер і локальна база);
- образ сайту з `frontend/Dockerfile`: Node той самий, що в `frontend/.nvmrc`, збірка, далі на ньому Nginx: `nginx -t` без попереджень, редірект на HTTPS, шлях Let's Encrypt, HTTPS віддає зібрану сторінку і її JS, стиснення gzip, кеш файлів збірки на рік і `no-cache` для `index.html`, `/api/` без backend → 503, маршрути React, HTTP/2, заголовки безпеки;
- `infra/db/roles.sql` на PostgreSQL, налаштованому як Azure: права `marketplace_owner` і `marketplace_app`.

Ті самі перевірки локально, з кореня репозиторію (потрібен Docker):

```bash
bash infra/ci/test-nginx.sh
bash infra/ci/test-db-roles.sh
```

Збірку коду перевіряє [.github/workflows/build.yml](../.github/workflows/build.yml): backend — збірка Docker-образу з `backend/FutureShopBackend/Dockerfile`, frontend — `npm ci`, лінтер і збірка на версії Node з `frontend/.nvmrc`. Локально, з кореня репозиторію:

```bash
docker build -f backend/FutureShopBackend/Dockerfile -t marketplace-backend:ci backend
cd frontend && npm ci && npm run lint && npm run build
```

Далі в тій самій перевірці backend запускається з базою, як при викладці: PostgreSQL, налаштований як Azure, ролі з `infra/db/roles.sql`, міграції самодостатнім пакетом (EF bundle) під `marketplace_owner`, backend з Redis під `marketplace_app`. Перевіряється, що міграції застосовуються, `marketplace_app` має права на всі нові таблиці й послідовності, backend працює не від root і `/api/health` бачить базу. Локально:

```bash
bash infra/ci/test-backend.sh
```

Версії образів скрипти не вписують окремо, а беруть із `docker-compose.yml`, `dev/docker-compose.yml` і Dockerfile: оновили версію там — перевірки підхопили її самі.

## Оновлення версій (Dependabot)

Версії закріплені (у npm точні версії фіксує `package-lock.json`) і змінюються лише через PR. Раз на місяць, 1-го числа, Dependabot ([.github/dependabot.yml](../.github/dependabot.yml)) сам відкриває такі PR для GitHub Actions, образів Docker, NuGet і npm: дрібні оновлення одним PR на кожен вид, великі (лише Actions і Docker) — кожне окремо. Їх перевіряють ті самі автоперевірки й ревʼю, що й звичайні PR.

Обмеження: PostgreSQL лише в межах 17 (як в Azure), .NET лише в межах 10 (LTS), Nginx лише patch стабільної гілки. NuGet і npm — лише patch (виправлення помилок), не раніше ніж через тиждень після виходу; більші оновлення програмісти роблять самі, коли вирішать.

Після злиття PR з новим образом на сервері недостатньо `git pull`, контейнер треба перестворити (`/opt/marketplace`):

```bash
sudo git pull --ff-only
sudo docker compose pull
sudo docker compose up -d --build
```

`pull` оновлює готові образи (certbot), `--build` перебирає образ сайту, якщо змінились Node або Nginx у `frontend/Dockerfile`. Certbot окремо оновлювати не треба: таймер запускає його через `docker compose run`, і нова версія підтягнеться сама.

## Сайт (frontend)

Nginx працює на своєму образі: [frontend/Dockerfile](../frontend/Dockerfile) спершу збирає frontend на Node, а в готовий образ кладе лише Nginx і зібрані файли. Конфіг Nginx в образ не зашитий, він підключається з `infra/nginx/conf.d`.

Поки немає автоматичної викладки, після злиття змін у frontend образ збираємо на сервері (`/opt/marketplace`):

```bash
sudo git pull --ff-only
sudo docker compose up -d --build
sudo docker image prune -f        # прибрати старі версії образу
```

Сайт перезапускається за кілька секунд. Зміни лише в конфігу Nginx збирати не треба: `sudo docker compose exec nginx nginx -s reload`.

## Backend на сервері

Backend і Redis працюють у контейнерах поруч із Nginx (`docker-compose.yml`). Назовні відкритий лише Nginx: `/api/` він передає backend, а фото товарів (`/uploads/`) віддає сам із папки, яку заповнює backend. База — у Azure ([db/README.md](db/README.md)).

Образ backend і пакет міграцій збираємо **не на сервері**: для .NET SDK 1 ГБ пам'яті замало. Поки немає автоматичної викладки — на своєму комп'ютері (WSL, з кореня репозиторію), далі передаємо на сервер.

Для `scp` і `ssh` сервер зручно один раз описати у `~/.ssh/config` (користувач і ключ — свої):

```
Host marketplace
    HostName diploma-marketplace.denmarkeast.cloudapp.azure.com
    User <користувач>
    IdentityFile ~/.ssh/<ключ>
    IdentitiesOnly yes
```

### Перший запуск

Усе за один захід: після `git pull` backend у `docker-compose.yml` чекає файл `.env`, і без нього не працює жодна команда `docker compose` (зокрема продовження сертифіката).

0. На сервері: swap (без нього збірці сайту поруч із backend може не вистачити пам'яті) і свіжий код:

   ```bash
   free -m                          # рядок Swap: близько 2047; якщо 0 — додати файл підкачки на 2 ГБ
   cd /opt/marketplace && sudo git pull --ff-only
   ```

1. Папки на сервері для фото і ключів входу (Data Protection). Власник — користувач, під яким працює backend у контейнері (UID 1654):

   ```bash
   sudo mkdir -p /var/lib/marketplace/uploads /var/lib/marketplace/dataprotection
   sudo chown 1654:1654 /var/lib/marketplace/uploads /var/lib/marketplace/dataprotection
   sudo chmod 700 /var/lib/marketplace/dataprotection
   ```

2. Паролі — у `/opt/marketplace/.env` (зразок — [.env.example](../.env.example)). Пароль `marketplace_app` вписує адмін сам:

   ```bash
   sudo cp .env.example .env && sudo chmod 600 .env && sudo nano .env
   ```

3. Міграції під `marketplace_owner`. Пакет міграцій (EF bundle) — на своєму комп'ютері, самодостатній під Linux:

   ```bash
   docker run --rm -v "$PWD/backend:/src:ro" -v /tmp:/out mcr.microsoft.com/dotnet/sdk:10.0.404 bash -c '
       mkdir /work && tar -C /src --exclude=bin --exclude=obj -cf - . | tar -C /work -xf - && cd /work/FutureShopBackend &&
       dotnet tool restore && dotnet restore FutureShopBackend.Api.csproj &&
       dotnet ef migrations bundle --project ../FutureShopBackend.Infrastructure/FutureShopBackend.Infrastructure.csproj \
           --startup-project FutureShopBackend.Api.csproj --self-contained -r linux-x64 -o /out/efbundle --force'
   scp /tmp/efbundle marketplace:/tmp/
   ```

   На сервері (база доступна лише звідти; пароль `marketplace_owner` запитає `read`):

   ```bash
   chmod +x /tmp/efbundle
   read -rsp 'Пароль marketplace_owner: ' PW; echo
   DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 /tmp/efbundle --connection \
       "Host=pg-marketplace-diploma.postgres.database.azure.com;Database=marketplace;Username=marketplace_owner;Password=$PW;SSL Mode=VerifyFull;GSS Encryption Mode=Disable"
   unset PW; rm /tmp/efbundle
   ```

4. Образ backend — на своєму комп'ютері, далі одразу на сервер:

   ```bash
   docker build -f backend/FutureShopBackend/Dockerfile -t marketplace-backend:local backend
   docker save marketplace-backend:local | gzip | ssh marketplace 'gunzip | sudo docker load'
   ```

5. Запуск на сервері. Спершу збираємо образ сайту, поки старий працює. Далі перший раз — через `down`: у мережі сервісів тепер стала підмережа, стару мережу треба перестворити (сайт кілька секунд недоступний):

   ```bash
   sudo docker compose build nginx
   sudo docker compose down
   sudo docker compose up -d
   curl -s https://diploma-marketplace.denmarkeast.cloudapp.azure.com/api/health    # {"status":"healthy","database":"up"}
   ```

### Оновлення backend

Після злиття змін у backend (поки немає автоматичної викладки). Папки, `.env` і `down` уже не потрібні, сайт не зупиняється:

1. На своєму комп'ютері, зі свіжого `main`: пакет міграцій (команда з кроку 3) і `scp /tmp/efbundle marketplace:/tmp/`. Якщо нових міграцій немає, кроки 1–2 можна пропустити.
2. На сервері — міграції, як у кроці 3. Спершу міграції, потім новий код: стара версія backend має працювати з оновленою базою (правило в CONTRIBUTING). Якщо міграції впали — зупинитись, сайт працює як раніше.
3. Поточний образ на сервері зберігаємо під тегом `prev` (для відкату), далі на своєму комп'ютері — новий образ, як у кроці 4:

   ```bash
   ssh marketplace 'sudo docker tag marketplace-backend:local marketplace-backend:prev'
   docker build -f backend/FutureShopBackend/Dockerfile -t marketplace-backend:local backend
   docker save marketplace-backend:local | gzip | ssh marketplace 'gunzip | sudo docker load'
   ```

4. На сервері:

   ```bash
   cd /opt/marketplace && sudo git pull --ff-only
   sudo docker compose up -d backend          # перестворює лише backend: /api/ кілька секунд відповідає 502, вхід не злітає
   # Чекаємо до 30 с, поки backend підніметься; лише якщо /api/health відповів 200 — прибираємо образи без тегу (prev лишається)
   curl -sSf -w '\n' --retry 10 --retry-delay 3 --retry-all-errors \
       https://diploma-marketplace.denmarkeast.cloudapp.azure.com/api/health && sudo docker image prune -f
   ```

   Якщо новий backend не працює — повернути попередній:

   ```bash
   sudo docker tag marketplace-backend:prev marketplace-backend:local && sudo docker compose up -d backend
   ```

### Тестові дані (моки) в каталозі

Поки адреси API у frontend і backend не узгоджені, каталог показує тестові дані, а вхід, реєстрація і профіль уже працюють із backend. Вимкнути моки — на сервері, без PR:

```bash
echo 'VITE_USE_MOCKS=false' | sudo tee -a /opt/marketplace/.env
sudo docker compose up -d --build nginx
```

## База даних

Ролі, права і перше налаштування бази в Azure — [db/README.md](db/README.md).
