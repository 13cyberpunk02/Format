<h1 align="center">Формат</h1>

<p align="center">
  <b>Русский</b> · <a href="README.en.md">English</a>
</p>

<p align="center">
  Внутренний сервис печати чертежей: загрузил PDF - получил листы на плоттере и МФУ,<br>
  разложенные на рулоне с наименьшим расходом бумаги.
</p>

<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="C#" src="https://img.shields.io/badge/C%23-14-239120">
  <img alt="EF Core" src="https://img.shields.io/badge/EF_Core-PostgreSQL-512BD4?logo=dotnet&logoColor=white">
  <img alt="Angular 22" src="https://img.shields.io/badge/Angular-22-DD0031?logo=angular&logoColor=white">
  <img alt="TypeScript 6" src="https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white">
  <img alt="Tailwind CSS 4" src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?logo=tailwindcss&logoColor=white">
</p>
<p align="center">
  <img alt="PostgreSQL 17" src="https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white">
  <img alt="SeaweedFS" src="https://img.shields.io/badge/SeaweedFS-S3-2E8B57">
  <img alt="CUPS" src="https://img.shields.io/badge/CUPS-HP--GL%2F2_600_dpi-555555?logo=linux&logoColor=white">
  <img alt="Ghostscript" src="https://img.shields.io/badge/Ghostscript-PDF_%E2%86%92_RTL-555555">
  <img alt="Docker Compose" src="https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white">
  <img alt="nginx" src="https://img.shields.io/badge/nginx-TLS-009639?logo=nginx&logoColor=white">
</p>
<p align="center">
  <img alt="xUnit" src="https://img.shields.io/badge/%D1%82%D0%B5%D1%81%D1%82%D1%8B-xUnit-5E1F87">
  <img alt="Vitest" src="https://img.shields.io/badge/%D1%82%D0%B5%D1%81%D1%82%D1%8B-Vitest-6E9F18?logo=vitest&logoColor=white">
  <img alt="Плоттер Canon TM-300" src="https://img.shields.io/badge/%D0%BF%D0%BB%D0%BE%D1%82%D1%82%D0%B5%D1%80-Canon_TM--300_914_%D0%BC%D0%BC-C00000">
  <img alt="МФУ Konica Minolta bizhub C654" src="https://img.shields.io/badge/%D0%9C%D0%A4%D0%A3-bizhub_C654-0060A9">
</p>

<p align="center">
  <a href="#возможности">Возможности</a> ·
  <a href="#правила-раскладки">Правила раскладки</a> ·
  <a href="#как-это-устроено">Как это устроено</a> ·
  <a href="#запуск-на-сервере">Запуск</a> ·
  <a href="#настройка">Настройка</a> ·
  <a href="#разработка">Разработка</a> ·
  <a href="#что-стоит-знать-при-эксплуатации">Эксплуатация</a>
</p>

---

Сотрудник загружает PDF и указывает число копий, а сервис сам определяет формат каждого листа, решает,
на каком устройстве его печатать, раскладывает листы на рулоне так, чтобы тратить меньше бумаги,
и отправляет на печать.

| Что печатается | Где | Как |
|---|---|---|
| A4 и A3 | офисное МФУ Konica Minolta bizhub C654 | A4 при желании с перфорацией |
| Всё остальное | плоттер Canon TM-300, рулон 914 мм | масштаб 1:1, HP-GL/2 600 dpi, цвет - по листу |

## Возможности

- Загрузка PDF: многостраничный файл делится на листы, формат определяется по размеру страницы.
- Поддержка сканов: лист может отличаться от формата до 50 мм по каждой стороне (A4 и A3 - до 15 мм).
- Раскладка на рулоне с предпросмотром и расчётом расхода бумаги до отправки в печать.
- Размер печати вручную: по умолчанию лист печатается в своём размере, но для любого листа (или сразу
  для всего комплекта) можно выбрать другой формат или свой размер. Чертёж вписывается в него целиком
  с сохранением пропорций, рядом показан масштаб. Например, A1 уменьшить до A3 для МФУ или скан с
  отклонением напечатать ровно в A1. A4 и A3 уходят на МФУ, остальное и свой размер - на плоттер.
- Просмотр чертежа прямо в приложении: фактический размер, ближайший формат и отклонение от него.
  Работает и для листов, которые сервис не принял, - чтобы понять, что с ними не так.
- Мои задания: статус, ход печати, отмена, повтор после ошибки.
- Общая очередь: видно, кто стоит впереди на плоттере и на принтере. Только просмотр.
- Администрирование: очередь цеха, все заказы, пользователи.
- Тёмная и светлая тема.

## Правила раскладки

Полная таблица форматов - в [`format.xlsx`](format.xlsx), в приложении - кнопка «Правила печати».

1. A4 и A3 идут на офисный принтер, остальные форматы - на плоттер.
2. Бумага на плоттере расходуется по длине рулона. Если длинная сторона листа помещается поперёк рулона
   (A4x3, A4x4, A3x3, A2, A1), лист поворачивается.
3. Несколько копий одного чертежа печатаются парами на одном листе. Две A2 дают лист A1. Исключение - A4x3.
4. Разные чертежи с одинаковой короткой стороной (A4x4-A4x9, A2, A3x4-A3x7) кладутся рядом, если это
   экономит бумагу. Более короткий центрируется по длине.
5. Масштаб всегда 1:1. Место на рулоне отводится по настоящему размеру листа, а не по номиналу формата,
   поэтому сканы печатаются целиком.
6. Формат, который шире печатной зоны рулона (A0x2), отклоняется при загрузке.

Логика раскладки - в `src/Shared/Format.Layout`: `FormatCatalog` (форматы и допуски),
`FormatValidator` (что можно напечатать), `LayoutPlanner` (раскладка).

## Как это устроено

```
браузер ──HTTPS──> web (nginx + Angular)
                    ├─ /api/auth      ─> auth     ─┐
                    ├─ /api/drawings  ─> storage  ─┼─> postgres
                    └─ /api/print     ─> print    ─┘
                                          │   └──> storage (файлы чертежей)
                       storage ──> seaweedfs (S3)
                       print   ──> cups ──> плоттер и МФУ
```

| Сервис | Что делает |
|---|---|
| `auth` | Вход, JWT (подпись RSA), обновление сессии по cookie, пользователи |
| `storage` | Приём PDF, разбиение на листы, определение формата, библиотека чертежей |
| `print` | Предпросмотр раскладки, заказы, очередь, сборка листов рулона, отправка в CUPS, отслеживание заданий |
| `web` | Angular-приложение и обратный прокси с TLS |
| `cups` | Сервер печати с очередями `plotter` и `office` |
| `postgres` | Три базы: `format_auth`, `format_storage`, `format_print` |
| `seaweedfs` | Хранилище файлов чертежей (S3) |

Стек: .NET 10 (minimal API, EF Core, Npgsql, PDFsharp), Angular 22, Tailwind CSS 4, pdf.js, PostgreSQL 17,
SeaweedFS, CUPS.

### Структура репозитория

```
src/Services/Auth|Storage|Print   сервисы
src/Shared/Format.Layout          форматы и раскладка - общая для storage и print
src/Shared/Format.Security        проверка JWT
src/Shared/Format.ServiceDefaults секреты из файлов, миграции при старте
frontend/                         Angular-приложение и конфигурация nginx
deploy/                           docker-compose, образ CUPS, скрипты секретов и сертификатов
tests/                            тесты раскладки, печати и хранения
```

## Запуск на сервере

Нужны Docker с Compose и доступ с сервера к принтерам по сети. Все команды - из корня репозитория.

**1. Секреты.** Пароли, ключи и первый администратор. Создаются один раз; повторный запуск ничего не
перезапишет. Почта должна быть в разрешённом домене (см. `Users__AllowedEmailDomain`).

```sh
docker run --rm -v "$PWD/deploy/secrets:/secrets" --entrypoint sh alpine/openssl /secrets/make-secrets.sh admin@ite.spb.ru
```

Скрипт выведет почту и пароль первого администратора. Пароль стоит сменить в профиле после первого входа.

**2. Сертификат** для адреса, по которому будут открывать сервис:

```sh
docker run --rm -v "$PWD/deploy/certs:/certs" --entrypoint sh alpine/openssl /certs/make-certs.sh print.ite.spb.ru
```

Создаётся собственный центр сертификации `deploy/certs/ca.crt`. Чтобы браузеры не ругались, его нужно
добавить в доверенные на рабочих местах.

**3. Запуск:**

```sh
docker compose -f deploy/docker-compose.yml up -d --build
```

Базы данных, таблицы и бакет для чертежей создаются сами. Сервис откроется по `https://<адрес сервера>`.

**Проверка состояния:**

```sh
docker compose -f deploy/docker-compose.yml ps -a
docker compose -f deploy/docker-compose.yml logs print cups --tail 100
```

`seaweedfs-init` в состоянии `Exited (0)` - это норма: он создаёт бакет и завершается.

**Обновление** после `git pull` - та же команда запуска. Данные хранятся в томах `format_pgdata`,
`format_seaweed` и `format_spool` и при пересборке сохраняются.

### Проверка без настоящих принтеров

Вместо плоттера и МФУ подставляются виртуальные PDF-принтеры, «напечатанное» складывается
в `deploy/cups-dev/out`:

```sh
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.local.yml up -d --build
```

## Настройка

Всё настраивается в `deploy/docker-compose.yml`.

### Плоттер и раскладка

| Параметр | Значение | Что значит |
|---|---|---|
| `Plotter__RollWidth` | 914 | Ширина рулона, мм |
| `Plotter__SideMargin` | 3 | Непечатаемое поле с каждого края рулона, мм |
| `Plotter__Gap` | 10 | Зазор между двумя чертежами на одном листе, мм |
| `Plotter__LeadMargin` | 10 | Запас перед чертежом по длине, мм |
| `Plotter__TrailMargin` | 0 | Запас после чертежа по длине, мм |
| `Plotter__FormatTolerance` | 50 | Допустимое отклонение листа от формата, мм |
| `Plotter__OfficeFormatTolerance` | 15 | То же для A4 и A3, мм |
| `Plotter__PairOnlyIfSaves` | false | Клеить дубли в пары, только если это экономит рулон |

Эти параметры должны совпадать у `storage` и `print` - в compose они заданы один раз общим блоком.

### Принтеры

| Параметр | Что значит |
|---|---|
| `PLOTTER_URI`, `OFFICE_URI` | Сетевые адреса плоттера и МФУ |
| `PLOTTER_MODEL`, `OFFICE_MODEL` | `everywhere` (без драйвера) или путь к PPD внутри образа CUPS. Плоттер - `format-plotter.ppd` (HP-GL/2, 600 dpi) |
| `OFFICE_OPTIONS` | Установленное оборудование МФУ, например финишер и дырокол |
| `Cups__Plotter__JobOptions__*` | Параметры каждого задания на плоттер: подача, качество, обрезка |
| `Cups__Office__JobOptions__*` | Параметры каждого задания на МФУ |
| `Cups__Office__PunchJobOptions__*` | Что добавить к заданию, если заказана перфорация. Пусто - перфорация в интерфейсе не предлагается |

### Прочее

| Параметр | Что значит |
|---|---|
| `Users__AllowedEmailDomain` | Домен почты, с которым можно заводить пользователей |
| `Pickup__Location`, `Pickup__Hours` | Где и когда забирать напечатанное - показывается пользователям |
| `Jwt__AccessTokenMinutes` | Срок жизни токена доступа |

## Разработка

Нужны .NET SDK 10, Node.js 22 и Docker.

**1. Окружение** - PostgreSQL, SeaweedFS и CUPS с виртуальными принтерами:

```sh
docker compose -f deploy/docker-compose.dev.yml up -d
```

**2. Сервисы** - каждый в своём терминале. Настройки для разработки лежат в `appsettings.Development.json`,
миграции применяются при старте, ключ подписи JWT создаётся сам.

```sh
dotnet run --project src/Services/Auth/Format.Auth.Api        # http://localhost:5169
dotnet run --project src/Services/Storage/Format.Storage.Api  # http://localhost:5133
dotnet run --project src/Services/Print/Format.Print.Api      # http://localhost:5134
```

**3. Интерфейс:**

```sh
cd frontend
npm install
npm start    # http://localhost:4200, запросы /api проксируются на сервисы
```

Первый администратор для разработки задан в `appsettings.Development.json` сервиса `auth`.

### Тесты

```sh
dotnet test Format.slnx          # раскладка, печать, хранение
cd frontend && npm test          # интерфейс
```

Тест `CupsIntegrationTests` проверяет отправку в CUPS, только если тот доступен по `localhost:631`
(окружение из шага 1). Без него тест молча завершается успехом.

### Миграции базы

```sh
dotnet tool restore
dotnet ef migrations add <Название> --project src/Services/Print/Format.Print.Api
```

Для других сервисов - путь к их проекту. Применять вручную не нужно: сервис сделает это при запуске.

## Что стоит знать при эксплуатации

- **Плоттер печатает на языке HP-GL/2 в 600 dpi.** По IPP он принимает растр только в 300 dpi, и тонкий
  пунктир чертежа в нём пропадает. Поэтому очередь `plotter` отправляет данные на порт 9100: фильтр
  `deploy/cups/hpgl` растрирует PDF Ghostscript'ом в 600 dpi и упаковывает в HP RTL.
  Лист печатается 1:1 размером страницы PDF, размер листа передаётся плоттеру - лишней бумаги
  он не отматывает. Особенности:
  - цвет выбирается для каждого листа сам: лист, где есть хоть что-то цветное, идёт в цвете (24 бита),
    остальные - чёрно-белыми (1 бит, серое точками). Цветной лист - это примерно в 24 раза больше данных,
    поэтому цветной A0 готовится и передаётся дольше;
  - с каждого края рулона срезается непечатаемое поле 3 мм (`*FmtSideMargin` в
    `deploy/cups/hpgl/format-plotter.ppd`) - плоттер начинает растр от края печатной зоны;
  - подача, качество и обрезка берутся из настроек на панели плоттера. Качество печати HP-GL/2 на панели
    должно стоять «Быстрое»: в высоком качестве каретка ходит в разы медленнее, а пунктир и мелкий текст
    в быстром видны так же. Из задания качество не меняется - команду `QL` плоттер пропускает. После
    сброса настроек или замены плоттера это значение нужно выставить заново;
  - «напечатано» в сервисе означает «плоттер принял задание».

  Фирменный драйвер Canon для Linux печатает в 600 dpi, но только стандартными форматами и всегда
  с подгонкой под лист, поэтому для печати 1:1 не подходит.
- **Запасной режим плоттера - IPP, 300 dpi** (`PLOTTER_MODEL: everywhere`, адрес `ipp://`, см. комментарий
  в `deploy/docker-compose.yml`). В нём из описания очереди убираются стандартные форматы - иначе CUPS
  подменяет похожий размер (лист 914×604 мм на ARCH D) и печатает повёрнутым и не в масштабе, - а тонкие
  линии утолщаются на пиксель фильтром `deploy/cups/thicken`, чтобы пунктир пропечатывался; текст и
  толстые линии при этом полнеют на 0,085 мм. Подробности - в `deploy/cups/entrypoint.sh`.
- **Принтер недоступен при запуске.** CUPS повторяет попытку создать очередь каждые 30 секунд;
  до тех пор принтер в интерфейсе показан как недоступный.
- **Заказ в статусе «ошибка»** можно повторить: уже напечатанные листы второй раз не отправляются.
  Файлы упавших заказов хранятся 7 дней.
- **A4 и A3 больше формата** печатаются 1:1, и то, что выходит за лист, не печатается. Сервис
  предупреждает об этом в списке задания и в просмотре.
- **Секреты и сертификаты** (`deploy/secrets`, `deploy/certs`) в репозиторий не попадают. При переносе
  на другой сервер их нужно перенести вместе с томами, иначе база не откроется со старым паролем.
