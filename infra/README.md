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

# Перед кроком 3 — файл .env (розділ «Backend на сервері», кроки 1–2): без нього не працює жодна команда docker compose

# 3. Перший сертифікат (Nginx ще не запущений, порт 80 вільний)
sudo docker compose run --rm -p 80:80 certbot certonly --standalone \
  -d diploma-marketplace.denmarkeast.cloudapp.azure.com \
  --register-unsafely-without-email --agree-tos

# 4. Запуск сайту і backend — скриптом викладки, розділ «Викладка (CD)»

# 5. Автопродовження сертифіката (таймер systemd)
sudo cp infra/systemd/cert-renew.service infra/systemd/cert-renew.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now cert-renew.timer

# 6. Моніторинг — розділ «Моніторинг»

# 7. Бекапи — розділ «Бекапи»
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
- образ сайту з `frontend/Dockerfile`: Node той самий, що в `frontend/.nvmrc`, збірка, далі на ньому Nginx: `nginx -t` без попереджень, редірект на HTTPS, шлях Let's Encrypt, HTTPS віддає зібрану сторінку і її JS, стиснення gzip, кеш файлів збірки на рік і `no-cache` для `index.html`, `/api/` без backend → 502, маршрути React, HTTP/2, заголовки безпеки;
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

Після злиття PR з новим образом Node, Nginx або .NET (Dockerfile) новий образ сайту чи backend ставить звичайна викладка (розділ «Викладка (CD)»). Новий Redis теж ставить викладка, бо від нього залежить backend: сесії лишаються в томі, сайт недоступний секунд 10–15.

Certbot окремо оновлювати не треба: таймер запускає його через `docker compose run`, і нова версія підтягнеться сама.

## Сайт (frontend)

Nginx працює на своєму образі: [frontend/Dockerfile](../frontend/Dockerfile) спершу збирає frontend на Node, а в готовий образ кладе лише Nginx і зібрані файли. Конфіг Nginx в образ не зашитий, він підключається з `infra/nginx/conf.d`.

Образ сайту збирає GitHub, на сервер його ставить скрипт викладки (розділ «Викладка (CD)»). Сайт перезапускається за кілька секунд. Зміни лише в конфігу Nginx збирати не треба: після `git pull` на сервері — `sudo docker compose exec nginx nginx -s reload`.

## Backend на сервері

Backend і Redis працюють у контейнерах поруч із Nginx (`docker-compose.yml`). Назовні відкритий лише Nginx: `/api/` він передає backend, а фото товарів (`/uploads/`) віддає сам із папки, яку заповнює backend. База — у Azure ([db/README.md](db/README.md)).

Образ backend і образ міграцій збираємо **не на сервері**: для .NET SDK 1 ГБ пам'яті замало. Їх збирає GitHub ([.github/workflows/deploy.yml](../.github/workflows/deploy.yml)) і кладе в GHCR.

Для `scp` і `ssh` сервер зручно один раз описати у `~/.ssh/config` (користувач і ключ — свої):

```
Host marketplace
    HostName diploma-marketplace.denmarkeast.cloudapp.azure.com
    User <користувач>
    IdentityFile ~/.ssh/<ключ>
    IdentitiesOnly yes
```

### Перший запуск

Без файлу `.env` не працює жодна команда `docker compose` (зокрема продовження сертифіката): у ньому паролі backend і версія образів.

0. На сервері: swap (запас пам'яті для backend, Redis і Nginx на 1 ГБ) і свіжий код:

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

3. Далі — розділ «Викладка (CD)»: налаштування один раз і перша викладка. Міграції скрипт викладки запускає сам.

## Викладка (CD)

Після злиття в `main` GitHub ([.github/workflows/deploy.yml](../.github/workflows/deploy.yml)) збирає три образи з номером коміту — `marketplace-backend`, `marketplace-migrations`, `marketplace-nginx` — і кладе в GHCR. Далі заходить на сервер користувачем `deploy`, а той може лише запустити скрипт викладки [scripts/deploy.sh](scripts/deploy.sh) (на сервері — `/usr/local/sbin/marketplace-deploy`). Скрипт:

1. перевіряє дані: коміт — 40 символів hex і з `main`, відбитки — `sha256:<64 hex>`; дві викладки разом не йдуть;
2. `git pull` до `main` — звідти `docker-compose.yml` і конфіг Nginx;
3. завантажує образи **за відбитком** (тег можна перевісити, відбиток ні). Не завантажились — стоп, сайт не змінився;
4. міграції під `marketplace_owner`. Впали — стоп, сайт працює на попередній версії;
5. записує версію в `.env` (`IMAGE_TAG`, `BACKEND_DIGEST`, `NGINX_DIGEST`) і перезапускає backend і Nginx. Redis не чіпає, якщо його версія не змінилась, вхід не злітає;
6. до 30 спроб чекає 200 від `/api/health` і головної (запит з самого сервера на 127.0.0.1) і звіряє, що контейнери на нових образах;
7. не пройшло — повертає попередню версію, у GitHub викладка червона. Пройшло — пише рядок в `/var/lib/marketplace/deploy-history` і прибирає образи, крім поточної і попередньої версій.

Викладка йде сама після кожного злиття в `main`, хвилини за три, разом із міграціями: тому міграції лише сумісні з попередньою версією backend (правило в [CONTRIBUTING](../CONTRIBUTING.md#міграції-бази)). Викласти `main` ще раз — Actions → deploy → Run workflow (гілка `main`). Якщо підряд злили кілька PR, викладка, що чекала в черзі, скасовується (cancelled) і викладається остання — це не помилка.

Чому так безпечно: ключ `deploy` не відкриває термінал і тунелі (`restrict`), запускає лише скрипт, без аргументів (`infra/sudoers/marketplace-deploy`), а скрипт приймає лише коміт із `main` і образи за відбитком. Хто злив у `main`, той змінює сервер, тому `main` захищений: PR, ревʼю, 5 перевірок, `docker-compose.yml`, `infra/` і `.github/` схвалюють лише адміни (CODEOWNERS).

### Налаштування один раз

1. На сервері — свіжий код, скрипт і правило sudo:

   ```bash
   cd /opt/marketplace && sudo git pull --ff-only
   # docker-compose.yml тепер бере версію з .env: поки не було першої викладки — нулі із зразка,
   # інакше не працюватиме жодна команда docker compose (зокрема продовження сертифіката)
   sudo grep -q '^BACKEND_DIGEST=' .env || sudo grep -E '^(IMAGE_TAG|BACKEND_DIGEST|NGINX_DIGEST)=' .env.example | sudo tee -a .env >/dev/null
   sudo install -m 755 infra/scripts/deploy.sh /usr/local/sbin/marketplace-deploy
   sudo visudo -cf infra/sudoers/marketplace-deploy && sudo install -m 440 infra/sudoers/marketplace-deploy /etc/sudoers.d/
   ```

2. Ключ для GitHub — на своєму комп'ютері, без пароля (його читає робот), і публічна частина на сервер:

   ```bash
   ssh-keygen -t ed25519 -N '' -C deploy@github-actions -f /tmp/deploy_key
   scp /tmp/deploy_key.pub marketplace:/tmp/
   ```

3. На сервері — користувач `deploy` без пароля і не в групі docker. Ключ лише запускає скрипт, файл ключів належить root:

   ```bash
   sudo adduser --disabled-password --gecos '' deploy
   sudo install -d -m 755 -o root -g root /home/deploy/.ssh
   echo "restrict,command=\"sudo -n /usr/local/sbin/marketplace-deploy\" $(cat /tmp/deploy_key.pub)" | sudo tee /home/deploy/.ssh/authorized_keys >/dev/null
   sudo chmod 644 /home/deploy/.ssh/authorized_keys && rm /tmp/deploy_key.pub
   ```

   Вхід для `deploy` — у `AllowUsers` ([ssh/custom.conf](ssh/custom.conf)). Поточну сесію SSH не закривати, поки не перевірили вхід:

   ```bash
   sudo cp infra/ssh/custom.conf /etc/ssh/sshd_config.d/custom.conf && sudo sshd -t && sudo systemctl restart ssh
   ```

   Перевірка зі свого комп'ютера: `ssh -i /tmp/deploy_key deploy@diploma-marketplace.denmarkeast.cloudapp.azure.com status` → «через SSH дозволено лише deploy».

4. Пароль `marketplace_owner` для міграцій — на сервері, поза папкою репозиторію, лише root:

   ```bash
   sudo install -d -m 700 /etc/marketplace
   sudo install -m 600 /dev/null /etc/marketplace/migrations.env && sudo nano /etc/marketplace/migrations.env
   ```

   Один рядок, без лапок:

   ```
   MIGRATIONS_CONNECTION=Host=pg-marketplace-diploma.postgres.database.azure.com;Port=5432;Database=marketplace;Username=marketplace_owner;Password=<пароль>;SSL Mode=VerifyFull;GSS Encryption Mode=Disable
   ```

5. GitHub: Settings → Environments → `production`:
   - Deployment branches and tags: лише `main` (секрети викладки не отримає workflow з іншої гілки);
   - секрет `DEPLOY_SSH_KEY` — вміст `/tmp/deploy_key`;
   - секрет `DEPLOY_KNOWN_HOSTS` — вивід `ssh-keyscan -t ed25519 diploma-marketplace.denmarkeast.cloudapp.azure.com`. Відбиток звірити: `ssh-keygen -lf` від цього рядка і на сервері `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`;
   - змінна `DEPLOY_HOST` — `diploma-marketplace.denmarkeast.cloudapp.azure.com`.

   Після цього ключ на своєму комп'ютері: `shred -u /tmp/deploy_key`.

6. Перша викладка: Actions → deploy → Run workflow. Попередньої версії ще немає, тож якщо вона не пройшла перевірку, автовідкату не буде: причина — у лозі job `deploy`, після виправлення запустити ще раз.

### Відкат і стан

```bash
sudo marketplace-deploy status                  # поточна версія і останні викладки
sudo marketplace-deploy rollback                # попередня версія з історії
sudo marketplace-deploy rollback <коміт>        # конкретна версія з історії
```

Відкат повертає лише образи і без міграцій: базу назад старий пакет не поверне, тому міграції мають бути сумісні з попередньою версією (правило в CONTRIBUTING). `docker-compose.yml` і конфіг Nginx лишаються від поточного `main`.

Якщо скрипт у репозиторії змінився, викладка попередить у лозі — оновити копію на сервері: `sudo install -m 755 /opt/marketplace/infra/scripts/deploy.sh /usr/local/sbin/marketplace-deploy`.

### Тестові дані (моки) в каталозі

Каталог працює з backend: товари беруться з бази. Повернути тестові дані (наприклад, для показу без бази) можна перемикачем `VITE_USE_MOCKS` у [.github/workflows/deploy.yml](../.github/workflows/deploy.yml): інше значення — новий коміт і новий образ сайту, тому через PR і далі звичайна викладка.

## Моніторинг

Дві незалежні перевірки: одна дивиться на сайт з інтернету, друга — на сервер зсередини.

| Хто | Що перевіряє | Як часто | Куди пише |
|---|---|---|---|
| UptimeRobot | головна (слово `Future Market`), `/api/health` (слово `"database":"up"`) | 5 хв | пошта |
| `check-server.sh` → Healthchecks.io, «Сервер» | сайт, `/api/health`, контейнери nginx, backend, redis | 10 хв | група в Telegram, пошта |
| `check-server.sh` → Healthchecks.io, «Диск і сертифікат» | диск > 80%, вільна пам'ять < 10%, сертифікату < 20 днів | 10 хв | група в Telegram, пошта |

[scripts/check-server.sh](scripts/check-server.sh) запускає таймер systemd. Скрипт сам нікому не пише: він надсилає сигнал у Healthchecks.io, а той сповіщає про проблему або якщо сигналу немає 20 хвилин (сервер упав, таймер зупинився).

В UptimeRobot тип перевірки — Keyword, не HTTP: звичайна надсилає `HEAD`, а `/api/health` відповідає лише на `GET`. Тривога — коли слова немає. Змінили заголовок сторінки в `frontend/index.html` — змінити і слово.

### Налаштування один раз

1. У Healthchecks.io — дві перевірки, «Сервер» і «Диск і сертифікат»: Period 10 хвилин, Grace Time 10 хвилин. Саме дві: сповіщення приходить лише при зміні стану, тож поки в одній висить «диск 85%», про нову поломку в ній не повідомить. Integrations → Telegram: додати бота `@HealthchecksBot` у групу, написати там `/start@HealthchecksBot` і підтвердити за його посиланням; увімкнути для обох перевірок.

2. Адреси для сигналів — звідти ж (Checks → Ping URL). Лише на сервері: хто знає адресу, може надіслати фальшиве «все добре».

   ```bash
   sudo install -d -m 700 /etc/marketplace
   sudo install -m 600 /dev/null /etc/marketplace/monitoring.env && sudo nano /etc/marketplace/monitoring.env
   ```

   Два рядки, без лапок:

   ```
   HC_SERVER=https://hc-ping.com/<перевірка «Сервер»>
   HC_DISK=https://hc-ping.com/<перевірка «Диск і сертифікат»>
   ```

3. Перший запуск вручну, далі таймер:

   ```bash
   cd /opt/marketplace
   sudo infra/scripts/check-server.sh
   sudo cp infra/systemd/check-server.service infra/systemd/check-server.timer /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now check-server.timer
   ```

### Стан і пробна тривога

```bash
systemctl list-timers check-server.timer                            # коли наступний запуск
sudo journalctl -u check-server -n 20                               # останні результати
sudo DISK_MAX=1 /opt/marketplace/infra/scripts/check-server.sh      # пробна тривога «диск», наступний запуск її зніме
```

## Бекапи

Щоночі о 04:30 [scripts/backup.sh](scripts/backup.sh) додає у сховище Azure копію бази і нові фото. Базу ще окремо бекапить сам Azure (7 днів, на будь-який момент), фото — лише цей скрипт.

| | База | Фото |
|---|---|---|
| Що | `pg_dump` під `marketplace_owner` | нові файли з `/var/lib/marketplace/uploads` |
| Де | контейнер `database` | контейнер `uploads` |
| Скільки зберігається | 30 днів, видаляє правило Azure | завжди |
| На сервері | остання копія в `/var/lib/marketplace/backup`, лише root | самі фото |

Сигнал «все добре» йде в Healthchecks.io, лише якщо копія бази читається цілком і Azure прийняв і базу, і фото. Не вдалося одне — друге все одно копіюється, але приходить тривога.

Ключа від сховища на сервері немає: Azure сам видає серверу тимчасову перепустку (managed identity), і вона дозволяє лише додавати нові файли. Хто зламає сервер, старих копій не прочитає і не видалить. Прочитати сховище скрипт теж не може, тому список відправлених фото веде сам (`photos-sent`), а щоночі додає пробний файл `check-…`: якщо його прийнято, відмова на фото означає «вже у сховищі», а не «немає прав».

### Налаштування один раз

1. Azure:
   - сховище `stmarketplacebackup` в окремій групі `rg-marketplace-backup`, інший регіон (Sweden Central), LRS; анонімний доступ і доступ за ключем вимкнені; видалене можна повернути 14 днів;
   - контейнери `database` і `uploads`;
   - правила Lifecycle management: `database/` і `uploads/check-` видаляти через 30 днів. Початок імені — разом із контейнером, інакше правило нічого не видалить;
   - на сервері (VM → Identity) увімкнути System assigned і дати цій identity власну роль з одним правом `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/add/action`, лише на контейнери `database` і `uploads`;
   - собі — роль Storage Blob Data Reader: без неї вміст копій не бачить навіть власник підписки.

2. Healthchecks.io: перевірка «Бекап», Period 1 день, Grace Time 2 години, Telegram увімкнено. Її адресу — рядком `HC_BACKUP=https://hc-ping.com/…` у `/etc/marketplace/monitoring.env`.

3. Перший запуск вручну, далі таймер:

   ```bash
   cd /opt/marketplace
   sudo infra/scripts/backup.sh
   sudo cp infra/systemd/backup.service infra/systemd/backup.timer /etc/systemd/system/
   sudo systemctl daemon-reload
   sudo systemctl enable --now backup.timer
   ```

Останні результати: `sudo journalctl -u backup -n 20`.

## База даних

Ролі, права і перше налаштування бази в Azure — [db/README.md](db/README.md).
