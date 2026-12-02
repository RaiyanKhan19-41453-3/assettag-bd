# AssetTag BD

[![CI](https://github.com/RaiyanKhan19-41453-3/assettag-bd/actions/workflows/ci.yml/badge.svg)](https://github.com/RaiyanKhan19-41453-3/assettag-bd/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-5.6-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

**QR-based corporate IT & office asset tracking for Bangladesh.** AssetTag BD replaces messy Excel sheets with a searchable asset register, instant QR checkouts, a full assignment history and maintenance logs — all isolated per customer organisation.

> **Status:** portfolio / early-stage product. Core workflows are implemented, tested and containerised; see [Remaining work](#remaining-work) for what a production launch still needs.

## Preview

Real screenshots captured from the Dockerized app with seeded sample data (`SEED_SAMPLE_DATA=true`); not production data.

| Dashboard | Asset register | QR scanner |
|---|---|---|
| <img src="docs/screenshots/dashboard.png" alt="Dashboard" width="300"> | <img src="docs/screenshots/assets.png" alt="Asset register" width="300"> | <img src="docs/screenshots/scanner.png" alt="QR scanner" width="300"> |

| Kiosk checkout | Admin settings |
|---|---|
| <img src="docs/screenshots/kiosk.png" alt="Kiosk checkout" width="300"> | <img src="docs/screenshots/admin-settings.png" alt="Admin settings" width="300"> |

## Highlights

- **QR-first workflow** — every asset gets a unique tag and generated QR PNG; scan it to assign or return in seconds.
- **Multi-tenant by design** — `TenantId` on every tenant-owned table with EF global query filters; cross-tenant reads return 404.
- **Real audit trail** — assignment history, maintenance tickets, condition notes and returned dates; status is kept consistent with the underlying records.
- **Excel → labels pipeline** — bulk-import assets from `.xlsx`, get row-level validation errors, then print A4 sheets of QR labels in one request.
- **Modern auth** — JWT access tokens, hashed rotating refresh tokens, single-use password resets, `token_version` revocation and role-based authorisation.
- **Production-minded** — structured JSON logs, health probes, Prometheus metrics, secret files, Caddy TLS, backups with a tested restore path, and CI that smoke-tests the production stack.

## Expanded platform features

The extra features in `docs/IMPLEMENTATION_PLAN.md` are implemented on top of the original MVP:

- **Physical inventory audits** — create a campaign, scan/count assets (idempotent per asset), then complete it and export a discrepancy report. The `/audit` page remains the append-only activity log; campaigns live under `/audit-campaigns`.
- **Locations, departments and vendors** — first-class tenant-owned records with unique names, linked from assets and users, and filterable in the register.
- **Notifications & reminders** — an inbox with unread badge plus a tenant-aware background worker that raises assignment-due, warranty-expiry and overdue-maintenance alerts.
- **Cost, vendor and depreciation data** — decimal purchase cost, useful life and derived book value on the dashboard; Bengali locale formatting is available in the SPA.
- **Photos & documents** — streaming per-asset uploads scanned by ClamAV and stored in MinIO with pre-signed downloads; no application/proxy upload size cap is configured (Kestrel/FormOptions unlimited, Nginx `client_max_body_size 0`).
- **Reports** — XLSX/CSV exports of assets, audit history and individual campaigns via ClosedXML.
- **Workflows** — asset request/approval, atomic transfer (close old assignment + open new one in one transaction), disposal with reason and SuperAdmin gate, and preventive maintenance schedules with generated tickets.
- **Handover evidence** — due dates and a canvas-captured signature on assignments, with signature payloads excluded from the audit log.
- **Custom fields** — category-aware field definitions with typed values on assets.
- **User lifecycle** — deactivate/reactivate users, change roles and departments, email-verified flags, self/last-admin safeguards and immediate token invalidation.
- **SLA & delegation** — escalation policies with warning/breach notifications, temporary approval delegations and an escalation history.
- **HRIS sync** — tenant-scoped user upserts by email with department creation, deactivation of missing users and an auditable run history.
- **Kiosk & bulk tools** — supervised self-service checkout with photo proof and printable receipts, bulk edit/assign/delete and duplicate detection.
- **Privacy & platform** — DSAR export/anonymize, retention policies, plan quotas and per-tenant branding on labels and emails.
- **Vendor services** — warranty claims and repair records against assets and vendors with costs and statuses.
- **Scheduled reports & analytics** — recurring XLSX/CSV delivery by email and 6-month trend charts on the dashboard.
- **Integrations** — hashed API keys (shown once, usable via `X-Api-Key`, optional read-only/expiry) and signed webhooks with delivery log and a transactional outbox. The `secret` returned once at webhook creation is the exact HMAC-SHA256 key for the `X-AssetTagBD-Signature` header.
- **Saved views & advanced search** — structured filters over cost, location, department and vendor, persisted per user.
- **Frontend platform** — Bengali/English i18n, dark mode, offline PWA scanner with a replay queue, barcode formats alongside QR, and shared pagination.

Foundations added with these features: database-enforced tenant writes, optimistic concurrency (`RowVersion`), immutable audit with an allowlist redactor, a PostgreSQL advisory lock around startup migrations, a distributed rate limiter, and a worker with explicit tenant context. See `docs/DESIGN_REVIEW.md` for why these came first.

## Stack

- **Backend:** ASP.NET Core 8 Web API, EF Core 8, PostgreSQL, Clean Architecture (Domain → Application → Infrastructure → API), MediatR + FluentValidation, BCrypt, JWT, QRCoder, ClosedXML, MailKit.
- **Frontend:** React 18 + TypeScript (Vite 8), TailwindCSS 3, React Router 7, TanStack Query 5, Axios, `html5-qrcode`.
- **DevOps:** multi-stage Dockerfiles, Nginx, Caddy with automatic HTTPS, Docker Compose, GitHub Actions.

## Quick start (Docker)

```bash
cp .env.example .env      # then edit the secrets
docker compose up -d --build
```

- Frontend: http://localhost:3000
- API: http://localhost:5080 (Swagger only when `ASPNETCORE_ENVIRONMENT=Development`)
- PostgreSQL: localhost:5432

The API applies EF migrations and seeds a default tenant with a SuperAdmin on startup. The login is whatever you set as `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` in `.env` (the template uses `admin@example.com` / `change-me-admin-password`). **Change these values before exposing the app.** Demo credentials on the login page only appear when `VITE_SHOW_DEMO_CREDENTIALS=true` is passed to the frontend build. The Compose build passes `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` through as `VITE_DEMO_EMAIL` / `VITE_DEMO_PASSWORD`, and only lists the sample manager/employee accounts when `SEED_SAMPLE_DATA=true`. See `frontend/.env.example`.

To onboard a customer, use **Create a company workspace** on the login screen (`POST /api/auth/signup-company`). That creates an isolated tenant plus its first SuperAdmin, who can invite IT Managers and Employees from the **Team** page. Public self-registration is disabled and emails are globally unique.

To browse Swagger with the Docker stack, set `ASPNETCORE_ENVIRONMENT=Development` in `.env` and recreate the API container (`docker compose up -d --force-recreate api`). Set `SEED_SAMPLE_DATA=true` at the same time for demo assets.

```bash
docker compose logs -f api
docker compose down                 # keep the database volume
docker compose down -v              # also delete the database
```

## Local development (without Docker)

```bash
docker run -d --name assettagbd -e POSTGRES_PASSWORD=postgres \
  -e POSTGRES_DB=assettagbd -p 5432:5432 postgres:16-alpine

dotnet restore AssetTagBD.sln
dotnet run --project src/AssetTagBD.API

# separate terminal
cd frontend && npm install && npm run dev
```

Set `VITE_API_URL=http://localhost:5080/api` in `frontend/.env` (see `.env.example`).

## Roles

| Role | Capabilities |
|---|---|
| SuperAdmin | Everything, including deleting assets and inviting privileged users |
| ITManager | Create/update assets, assign/return, scan, resolve maintenance, import |
| Employee | View assets, see **My assets** (items checked out to them), report maintenance issues |

The asset list is server-paginated (12 per page, sortable by name/tag/purchase date/status). Asset status stays consistent with the assignment record: an asset cannot be marked Assigned without an active assignment, or Available while one exists — use the Assign/Return actions instead. A database-level unique index guarantees at most one active assignment per asset even under concurrent requests.

Deleting an asset is a **soft delete**: it disappears from every query but its assignment and maintenance history is retained. Managers can view the **Activity log** (`GET /api/audit`), an append-only record written by the CQRS pipeline after every successful command, with actor, action, entity and a sanitized detail snapshot. Auth commands are excluded so secrets never enter the log.

## Project layout

```
src/
  AssetTagBD.Domain/         Entities, enums, no dependencies
  AssetTagBD.Application/    DTOs, validators, MediatR features, interfaces
  AssetTagBD.Infrastructure/ EF Core, repositories, JWT/BCrypt/QR/Excel/email services, migrations
  AssetTagBD.API/            Controllers, auth, exception middleware, health, metrics, seeding
frontend/                    React SPA (services → hooks → components → pages)
tests/                       96 xUnit integration + HTTP-pipeline tests
docker-compose*.yml          Development and production stacks
monitoring/                  Prometheus scrape config and alert rules
scripts/                     Backup and restore scripts
```

## Authentication

Access tokens are short-lived JWTs; refresh tokens are **hashed at rest**, expire after 7 days and **rotate on every use** (a replayed token is rejected). Password reset links are single-use, hashed, expire after one hour, and revoke every active session via a `token_version` stamp that is validated on each request.

`POST /api/auth/forgot-password` always returns the same message so account existence is never disclosed. Reset emails are sent through `SmtpEmailSender` when `Email:Smtp:Host` is configured (`SMTP_HOST` + `SMTP_USER` + `secrets/smtp_password.txt` in production). Without SMTP, a logging fallback is used **only** in dev/demo (`AUTH_EXPOSE_RESET_TOKEN=true`); in production it fails loudly rather than silently dropping emails. Requests are throttled to 5 per email per hour and issuing a new link invalidates earlier ones.

## Excel import & QR labels

IT Managers can bulk-import assets from **Assets → Import Excel**. The first worksheet must have a header row; recognised columns (case-insensitive, spaces optional) are:

| Column | Aliases | Required |
|---|---|---|
| Name | Asset Name, Asset | yes |
| Purchase Date | Purchase | yes |
| Category | Type | no (defaults to Other) |
| Asset Tag | Tag | no (auto-generated when blank) |
| Serial Number | Serial | no |
| Warranty Expiry Date | Warranty, Warranty Expiry | no |

Invalid rows are skipped with a row-numbered error list; valid rows are inserted in one transaction. **Print QR labels** opens an A4 sheet (3 × 8 labels) using a single batch request (up to 500 tags). A single label can also be printed from the asset detail page.

## Tests

Integration tests run against real PostgreSQL Testcontainers, so Docker must be running:

```bash
dotnet test AssetTagBD.sln
```

The 96 tests cover tenant isolation, company sign-up, invite-only registration, assignments, maintenance, import, pagination, token rotation/revocation, and an HTTP pipeline suite using `WebApplicationFactory` for auth status codes, role gates and cross-tenant 404s. CI (`.github/workflows/ci.yml`) runs on pushes/PRs to `main`/`master`: backend restore, NuGet vulnerability audit, build with `--warnaserror`, EF migration model/designer guard, and integration tests (PostgreSQL Testcontainer); frontend `npm ci`, `npm audit --audit-level=moderate`, lint (`oxlint`), and build (`tsc -b && vite build`); Docker image builds, production compose + Caddy config validation, and a production-stack smoke test (health, auth, dashboard/notifications/alerts, selected protected endpoints, and cookie/BFF + CSRF checks).

## Production deployment

`docker-compose.prod.yml` adds automatic TLS via Caddy (Let's Encrypt) and mounts secrets as files.

```bash
mkdir -p secrets
printf 'a-long-random-jwt-secret-at-least-32-chars' > secrets/jwt_secret.txt
# Username must match POSTGRES_USER and password must match db_password.txt.
printf 'Host=db;Port=5432;Database=assettagbd;Username=postgres;Password=a-strong-database-password' > secrets/db_connection.txt
printf 'a-strong-database-password' > secrets/db_password.txt
printf 'a-strong-initial-admin-password' > secrets/admin_password.txt
printf 'unused-if-no-smtp' > secrets/smtp_password.txt

export DOMAIN=assets.example.com
export EMAIL=you@example.com
# Must be a strong, non-default value; startup rejects minioadmin/change-me-*.
export MINIO_SECRET_KEY=a-strong-minio-secret-key
docker compose -f docker-compose.prod.yml up -d --build
```

Point **two** DNS records at this host: `assets.example.com` and
`objects.assets.example.com`. Caddy needs both for Let's Encrypt; without the
`objects.` record, Caddy cannot issue its certificate and every pre-signed
attachment URL fails. Inbound 80/443 must be reachable for ACME.

The API reads secrets through `SecretReader` (`JWT_SECRET_FILE`, `ConnectionStrings__DefaultConnection_FILE`, `Seed__AdminPassword_FILE`, `Email__Smtp__Password_FILE`), so images are identical across environments. Caddy proxies only `/api/*` to the API; no application port is published publicly. Health probes and `/metrics` are intentionally **not** routed through Caddy — scrape them on the internal Docker network (`api:8080`).

### Health, logs and metrics

- `/health/live` — process liveness (no dependencies)
- `/health/ready` — database connectivity
- `/metrics` — Prometheus metrics from `prometheus-net`
- Structured JSON logs on stdout (Serilog): `docker compose logs api | jq .`

Example Prometheus scrape config and alert rules are in `monitoring/`.

### Backups

```bash
scripts/backup.sh                       # backups/assettagbd_<timestamp>.dump.gz
scripts/backup-objects.sh               # mirror the MinIO bucket off-site
scripts/backup-offsite.sh                # copy the verified DB dump off-site
ASSUME_YES=1 scripts/restore.sh backups/assettagbd_....dump.gz
scripts/restore-drill.sh                 # restore into a throwaway DB and verify
# production:
COMPOSE_FILE=docker-compose.prod.yml scripts/backup.sh
```

Restore stops the API, recreates a clean schema and restores with `--single-transaction --exit-on-error`. Backups retain 14 days. **Test restores regularly** — a backup that has never been restored is only a hypothesis.

## Configuration

Runtime settings can be overridden with environment variables (see `.env.example`): `ConnectionStrings__DefaultConnection`, `Jwt__*`, `Seed__*`, `Auth__ExposeResetTokenInResponse`, `Email__Smtp__*`, `Cors__AllowedOrigins__*`.

## Production readiness

### Addressed in code

- **Attachments** — Stream to MinIO (S3-compatible) with tenant-scoped keys, pre-signed download URLs, and ClamAV scanning. No application/proxy upload size cap is configured (Kestrel/FormOptions unlimited, Nginx `client_max_body_size 0`); the legacy inline `bytea` column is migrated at startup. Images are configurable via `MINIO_IMAGE` / `CLAMAV_IMAGE`.
- **Auth** — HttpOnly SameSite cookies with double-submit CSRF for the SPA; Bearer clients still work. JWTs carry a `kid` and validate against current + previous secrets. Generic OIDC is implemented behind `Sso:Enabled`.
- **Email** — Generic `IEmailSender.SendAsync` plus single-use verification tokens. Email verification state is stored in `Users.EmailVerified` and surfaced in the Team UI. The logging sender refuses to run in production without SMTP.
- **Observability** — Prometheus + Alertmanager ship in the production compose, including the corrected readiness alert. The default Alertmanager receiver is a deliberate no-op until configured.
- **Backups** — `scripts/backup-offsite.sh` copies verified DB dumps off-site; `scripts/restore-drill.sh` restores into a throwaway database and verifies counts.
- **UX** — Real month-grid maintenance calendar, public privacy/terms pages, and optional live-demo link (`VITE_DEMO_URL`).

### Before production launch (operator checklist)

- Configure a real SMTP provider and verify email delivery/verification flows.
- Configure an off-site backup bucket and schedule `backup.sh` / `backup-offsite.sh` / `restore-drill.sh`.
- Point OIDC at your identity provider if SSO is required.
- Configure a real Alertmanager receiver; the shipped config discards alerts by default.
- Set strong secrets, DNS/TLS (`DOMAIN`, `objects.DOMAIN`), and a live demo URL (`VITE_DEMO_URL`) if needed.
