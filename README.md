# Grasp backend — auth-подсистема

Backend монолита Grasp. Аутентификация и авторизация выделены в функциональные модули
`Auth`, `Users`, `Roles`, `Auditing`; таблицы живут в отдельной схеме PostgreSQL `auth`,
поэтому бизнес-схемы не смешиваются с auth-данными.

## Архитектура и решения

| Решение | Обоснование |
|---|---|
| **Npgsql + Dapper, без EF Core** | SQL явный, без change tracking и автогенерации. Dapper убирает только boilerplate маппинга строк. |
| **Собственный мигратор** (`.sql` embedded + `auth.schema_migrations` + SHA-256 + `pg_advisory_lock`) | Ноль лишних зависимостей, защита от правки применённой миграции и параллельного запуска. |
| **Result/Error** | Бизнес-исходы — данные; исключения только для инфраструктуры и валидации. |
| **BCrypt cost 12 + SHA-256 refresh-токенов** | В БД нет ни паролей, ни действующих refresh-токенов в открытом виде. |
| **Ротация refresh + reuse detection** | `SELECT ... FOR UPDATE`; повторное использование отозванного токена отзывает все сессии. Транзакция коммитится даже при `Result.Failure`, иначе аудит и lockout-счётчик терялись бы. |
| **Security stamp** | Смена пароля/роли/блокировка сразу инвалидируют access-токены. |
| **RBAC на permission-клаймах** | Политики создаются по имени права (`permission:users.read`). |

## Структура

```
backend/
├── Grasp.sln
├── db/
│   ├── migrations/                 # 0001_auth_schema.up.sql/.down.sql, 0002_auth_seed...
│   └── migrate.ps1, migrate.sh     # up / down / down-all / reset / status
├── Grasp.Domain/
│   └── Modules/Auth/               # Users, Roles, Tokens, Auditing
├── Grasp.Application/
│   ├── Common/                     # Result, behaviors, IUnitOfWork/IClock/ICurrentUser
│   └── Modules/
│       ├── Auth/                   # Commands, Queries, Dtos, Abstractions, Options, Security
│       ├── Users/                  # Commands, Queries, Dtos, Mapping, IUserRepository
│       ├── Roles/                  # Queries, Dtos, Mapping, IRoleRepository
│       └── Auditing/               # Queries, Dtos, Mapping, IAuditLogRepository, IAuditWriter
├── Grasp.Infrastructure/
│   ├── Common/                     # DbSession, Unit of Work, мигратор, время
│   └── Modules/
│       ├── Auth/                   # Репозитории токенов, BCrypt/JWT, NoOp email
│       └── Users/ Roles/ Auditing/ # Репозитории модулей
├── Grasp.Api/
│   ├── Controllers/
│   │   └── Auth/ Users/ Roles/ Auditing/  # Контроллеры по модулям
│   ├── Common/ Middleware/ Security/ OpenApi/ HealthChecks/ Options/
│   └── Program.cs, DependencyInjection.cs
└── tests/
    ├── Grasp.UnitTests/
    └── Grasp.IntegrationTests/     # Testcontainers.PostgreSql
```

Правило раскладки: `Common` — общий код слоя, `Modules/<Feature>` — функциональные модули;
в API контроллеры собраны под `Controllers/<Feature>`, остальное — cross-cutting инфраструктура.

Зависимости: `Domain ← Application ← Infrastructure ← Api`. Внутри Application модули
ссылаются на общие порты из `Common`; `Auth` использует `Users`/`Roles`/`Auditing` как соседние модули.

## Схема БД

Схема `auth` — часть единственной БД `grasp`; таблицы auth-подсистемы не смешиваются
с будущими бизнес-схемами. Backend-контейнеры получают строку подключения из
`infra/postgres/.env` (`Host=postgres`), локальный запуск — `Host=localhost`.

- `auth.users`, `auth.roles`, `auth.permissions`, `auth.role_permissions`, `auth.user_roles`;
- `auth.refresh_tokens` (только SHA-256 хэши), `auth.user_tokens` (подтверждение email, сброс пароля);
- `auth.audit_logs` (jsonb metadata);
- `auth.schema_migrations` — журнал миграций.

Индексы: `users_normalized_email_uidx`, `refresh_tokens_token_hash_uidx`, частичный
`refresh_tokens_user_active_idx`, `user_tokens_user_purpose_active_idx`, `audit_logs_created_at_idx`,
`audit_logs_user_created_at_idx`. Ограничения `CHECK` — статусы, purpose, сроки, согласованность отзыва.

Миграции: `db/migrations/0001_auth_schema.up.sql` / `.down.sql`, `0002_auth_seed.up.sql` / `.down.sql`.
Скрипты встраиваются в мигратор; имя схемы настраивается `Migrations__Schema` (по умолчанию `auth`).

## Запуск

### Docker Compose

База одна: `infra/postgres` (БД `grasp`, внутри — схемы, включая `auth`).
Backend подключается к ней по внешней сети `grasp-net` и своего Postgres не поднимает.

```bash
# 1. База
cd infra/postgres
cp .env.example .env      # POSTGRES_PASSWORD и ConnectionStrings__Postgres
docker compose up -d --build

# 2. Backend
cd ../../backend
cp .env.example .env      # только JWT и настройки API
docker compose up --build -d
docker compose ps
```

Порядок: `grasp-postgres` (healthy) → `grasp-migrator` (`--migrate`) → `grasp-api`.
Swagger: http://localhost:8080/swagger, health: `/health/live`, `/health/ready`.

### Миграции и откат

```bat
db\migrate.cmd up        # создать схему auth и накатить seed
db\migrate.cmd status    # показать auth.* и журнал миграций
db\migrate.cmd down      # откатить последнюю миграцию
db\migrate.cmd down-all  # откатить все миграции
db\migrate.cmd reset     # удалить volume, поднять чистую БД и накатить всё
```

`migrate.cmd` запускает PowerShell с `-ExecutionPolicy Bypass`; для bash — `./db/migrate.sh up|down|down-all|reset|status`.
Скрипты `db/migrations/*.up.sql` и `*.down.sql` — источник истины для мигратора.
Скрипты сами поднимают `infra/postgres`; `reset` удаляет volume базы `grasp` и накатывает всё заново.

Схема создаётся мигратором, а не при старте `postgres`: если поднять только сервис `postgres`,
таблиц `auth.*` не будет — выполните `migrate.ps1 -Action up` или `docker compose up` целиком.

### Локально

```bash
# БД (одна на весь проект)
cd infra/postgres
docker compose up -d

# API
cd ../../backend/Grasp.Api
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=grasp;Username=grasp;Password=..."
dotnet user-secrets set "Jwt:SigningKey" "<32+ символов>"
dotnet run -- --migrate
dotnet run
```

`appsettings.Development.json` уже содержит локальную строку по умолчанию
(`Host=localhost;...;Password=change-me`), совпадающую с `infra/postgres/.env.example`.
Если пароль в `infra/postgres/.env` другой — переопределите через User Secrets или
`ConnectionStrings__Postgres`.

### Где задаётся строка подключения

Код читает `ConnectionStrings:Postgres` в `Grasp.Infrastructure/DependencyInjection.cs`
(ключ конфигурации `ConnectionStrings__Postgres`). Источники по приоритету:

1. переменная окружения `ConnectionStrings__Postgres` (Docker: `infra/postgres/.env`);
2. User Secrets (`dotnet user-secrets set "ConnectionStrings:Postgres" ...`);
3. `Grasp.Api/appsettings.Development.json` — локальный `localhost` и пароль `change-me`;
4. `Grasp.Api/appsettings.json` — пустая строка, чтобы секреты не попадали в репозиторий.

Если строка пустая, приложение падает на старте с явным сообщением, а не на первом запросе.

Логи: в Development — читаемый текст (`[HH:mm:ss LVL] сообщение`), в Production —
compact JSON (`appsettings.Production.json`), удобный для сборщиков логов.

## Конфигурация

| Переменная | Назначение | По умолчанию |
|---|---|---|
| `ConnectionStrings__Postgres` | Строка подключения (в `infra/postgres/.env`) | обязательна |
| `Jwt__SigningKey` | HMAC-ключ ≥ 32 символов | обязательна |
| `Jwt__Issuer`, `Jwt__Audience` | Валидация токена | `grasp` / `grasp-clients` |
| `Jwt__AccessTokenLifetime` / `RefreshTokenLifetime` | TTL токенов | `00:15:00` / `30.00:00:00` |
| `Auth__*` | Пароль, lockout, TTL писем, требование подтверждения email | см. `appsettings.json` |
| `Migrations__Schema` | Схема auth-таблиц | `auth` |
| `RateLimiting__*` | Лимиты auth/API | 20/мин на IP, 300/мин на пользователя |
| `Http__AllowedOrigins__0..` | CORS (пусто = закрыт) | — |
| `Http__TrustForwardedHeaders` | Доверять `X-Forwarded-*` за прокси | `false` |
| `Swagger__Enabled` | Swagger UI | `true` |

### Подтверждение email

Политика задаётся `Auth:RequireConfirmedEmailForLogin` (env `Auth__RequireConfirmedEmailForLogin`,
Docker — `REQUIRE_CONFIRMED_EMAIL`):

- `false` — вход разрешён без подтверждения. Регистрация по-прежнему создаёт одноразовый токен
  в `auth.user_tokens` и вызывает `IEmailSender` (сейчас NoOp), поэтому включение подтверждения позже
  не требует миграций и переделки API;
- `true` — вход только после `POST /api/v1/auth/confirm-email`.

По умолчанию: `false` в `appsettings.Development.json` и `.env.example`, `true` в `appsettings.json`
(безопасный дефолт для продакшена). Ответ регистрации `emailConfirmationRequired` отражает текущую политику.

## API (`/api/v1`)

| Метод | Путь | Доступ |
|---|---|---|
| POST | `/auth/register`, `/auth/login`, `/auth/refresh`, `/auth/logout` | анонимно |
| POST | `/auth/confirm-email`, `/auth/resend-confirmation`, `/auth/forgot-password`, `/auth/reset-password` | анонимно |
| POST | `/auth/logout-all`, `/auth/change-password` | JWT |
| GET | `/users/me` | JWT |
| GET | `/users`, `/users/{id}` | `users.read` |
| POST | `/users/{id}/roles` | `users.manage_roles` |
| PUT | `/users/{id}/status` | `users.manage` |
| DELETE | `/users/{id}/sessions` | `sessions.revoke` |
| GET | `/roles` | `roles.read` |
| GET | `/audit-logs` | `audit.read` |
| GET | `/health/live`, `/health/ready` | анонимно |

Первый администратор:

```sql
INSERT INTO auth.user_roles (user_id, role_id)
SELECT u.id, r.id
FROM auth.users u
CROSS JOIN auth.roles r
WHERE u.normalized_email = 'ADMIN@EXAMPLE.COM'
  AND r.name = 'admin'
ON CONFLICT (user_id, role_id) DO NOTHING;
```

## Тесты

```bash
cd backend
dotnet test
```

Unit — валидаторы, политика паролей, BCrypt/refresh-хэши, handlers (Moq).
Integration — `WebApplicationFactory` + `Testcontainers.PostgreSql`: регистрация → подтверждение → логин,
ротация refresh и reuse detection, lockout, смена пароля с отзывом сессий, RBAC, health, идемпотентность миграций.

## Безопасность

Реализовано: только хэши паролей/токенов; параметризованный SQL; ротация refresh и reuse detection;
security stamp; lockout; единый ответ на неверные креды; отсутствие оракула email в forgot/resend;
rate limiting; security headers; `no-store` для API; CORS закрыт по умолчанию; Serilog без секретов;
HSTS/HTTPS через конфиг; non-root контейнер; аудит критичных событий.

Перед продом: реальный `IEmailSender`, Vault/KMS и ротация ключа, TLS на прокси, распределённый
rate limiting (Redis), партиционирование `auth.audit_logs`, отдельная БД-роль без DDL, PITR-бэкапы,
мониторинг 401/423/429.
