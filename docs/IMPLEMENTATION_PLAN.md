# AssetTag BD — Feature Expansion Implementation Plan
> **Historical document.** Superseded by `README.md` and the current code.


Status: **implemented; hardening loop in progress**. This document is the contract for the implementation. It is deliberately
specific: every feature below maps to concrete entities, endpoints, files and tests.

## Guiding rules (non-negotiable)

1. Multi-tenancy: every tenant-owned entity gets `TenantId`, an EF global query filter in
   `AppDbContext.OnModelCreating`, a `HasIndex(e => e.TenantId)`, and handlers set it from
   `ICurrentUserService.TenantId`. Cross-tenant reads must return `NotFound` (404).
2. Never renumber existing enum values; append new ones.
3. All inbound `DateTime` values go through `.AsUtc()`.
4. Commands return `Result<T>` with `AppErrors` codes; controllers use `ToActionResult`.
5. Handlers use tracked reads for updates, `AsNoTracking()` for reads, one `SaveChangesAsync`,
   and `IWorkTransaction` + conditional `ExecuteUpdateAsync` for concurrency-sensitive writes.
6. New services/repositories must be registered in **both** `Infrastructure/DependencyInjection.cs`
   and `tests/.../TestFixture.cs` (`AddInfrastructureForTests`).
7. No secrets in `AuditEntries.Details`: name sensitive properties with `Password`, `Token`,
   `Secret`, `SignatureData`, `FileContent`, or `Key` and extend `AuditBehavior` redaction.
8. `dotnet` is only ever run inside Docker (`mcr.microsoft.com/dotnet/sdk:8.0`), never installed locally.

## Foundation fixes (before features)

Result of the hostile design review (see `docs/DESIGN_REVIEW.md`). These are **blocking** for the
feature work, not optional polish:

1. **Authoritative tenant context** — `OnTokenValidated` must re-read the DB user and verify
   `tenant_id` *and* `Role` match the claims, then expose `ITenantContext`. Add a `SaveChanges`
   interceptor that stamps `TenantId` on new tenant-owned entities and **rejects mismatches**;
   otherwise a forgotten `TenantId` silently writes invisible rows (`TenantId = Guid.Empty`).
   A `SystemTenantContext` must be used explicitly by background workers.
2. **Optimistic concurrency** — add `RowVersion` (`byte[]`, `IsConcurrencyToken`) + `UpdatedAt`
   to mutable entities; the middleware already maps `DbUpdateConcurrencyException` → 409, so
   clients get a real conflict instead of last-write-wins.
3. **Transactional consistency** — wrap each command, its child rows and its audit entry in one
   `IWorkTransaction`. Move email/webhook side effects out of the transaction into an
   `OutboxMessage` table + idempotent worker. No SMTP inside a DB transaction.
4. **Audit hardening** — replace the name-based blocklist with an **allowlist**
   (`AuditBehavior`); truncate details to 4000 chars; extend the verb list with `Dispose,
   Transfer, Approve, Reject, Complete, Record, Start, Generate, Schedule, Issue, Verify,
   Revoke, Upload, Save`; add a DB trigger denying UPDATE/DELETE on `AuditEntries`.
5. **Schema correctness** — make `IX_Assets_TenantId_AssetTag` **partial** (`DeletedAt IS NULL`)
   so soft-deleted tags can be reused; add composite indexes `(TenantId, Status)`,
   `(TenantId, Category)`, `(TenantId, AssignedToUserId, ReturnedDate)`,
   `(TenantId, OccurredAt DESC)`. Import: reject numeric `Enum.TryParse` results.
6. **Startup safety** — wrap `MigrateAsync` + seeding in a PostgreSQL advisory lock; make
   `DbSeeder` fully idempotent under concurrency; fix `DatabaseHealthCheck` to use
   `IServiceScopeFactory` instead of capturing a scoped DbContext in a singleton.
7. **Rate limiting** — replace the in-process static reset throttle with a distributed
   Postgres-backed limiter applied to login/signup/reset/scan/import endpoints.
8. Frontend: extract shared `Pagination`; move inline query keys into `queryKeys.ts`; add
   pagination to users/history/logs. Keep tokens out of the future offline scanner by using
   a cookie/BFF flow with HttpOnly cookies and CSRF; no localStorage tokens.

## Data model

### Extended existing entities
- `Asset`: `decimal? PurchaseCost`, `Guid? VendorId`, `Guid? LocationId`, `Guid? DepartmentId`,
  `string? Barcode`, `int? UsefulLifeMonths`, `DateTime? DisposedAt`, `string? DisposalReason`,
  `Guid? DisposedByUserId`. `AssetStatus` gains `Disposed = 5`.
- `Assignment`: `DateTime? DueDate`, `string? HandoverSignatureDataUrl`, `DateTime? SignedAt`.
- `User`: `Guid? DepartmentId`, `string? SsoProvider`, `string? SsoSubject`,
  `bool TwoFactorEnabled`, `string? TwoFactorSecret`. Keep legacy `Department` string.
- `MaintenanceLog`: `Guid? ScheduleId`, `DateTime? DueDate`.

### New entities (all `: BaseEntity`, all tenant-owned unless noted)
| Entity | Key fields |
|---|---|
| `Location` | `Name`, `Code?`, `Address?`, `Guid? ParentId`, `bool IsActive` |
| `Department` | `Name`, `Code?`, `bool IsActive` |
| `Vendor` | `Name`, `ContactEmail?`, `Phone?`, `Address?` |
| `AssetFile` | `AssetId`, `FileName`, `ContentType`, `long SizeBytes`, `string ObjectKey` (MinIO), `byte[]? Content` (legacy only), `string Kind`, `Guid UploadedByUserId`, `DateTime UploadedAt` |
| `CustomFieldDefinition` | `Name`, `Key`, `CustomFieldType FieldType`, `string? OptionsJson`, `bool IsRequired`, `bool IsActive`, `AssetCategory? Category` |
| `AssetCustomFieldValue` | `AssetId`, `Guid DefinitionId`, `string? Value` |
| `AuditCampaign` | `Name`, `AuditCampaignStatus Status`, `DateTime StartedAt`, `DateTime? CompletedAt`, `Guid CreatedByUserId`, `string? Notes` |
| `AuditCampaignItem` | `CampaignId`, `AssetId`, `AuditItemStatus Status`, `DateTime? CountedAt`, `Guid? CountedByUserId`, `string? Notes` |
| `Notification` | `Guid? UserId` (null = tenant-wide), `string Title`, `string Body`, `NotificationType Type`, `bool IsRead`, `DateTime CreatedAt`, `string? EntityType`, `Guid? EntityId` |
| `AssetRequest` | `Guid RequestedByUserId`, `AssetCategory? Category`, `string Description`, `DateTime? NeededBy`, `AssetRequestStatus Status`, `Guid? ReviewedByUserId`, `DateTime? ReviewedAt`, `string? DecisionNotes`, `Guid? CreatedAssetId`, `string? SignatureDataUrl` |
| `MaintenanceSchedule` | `AssetId`, `string Title`, `int IntervalDays`, `DateTime NextDueDate`, `bool IsActive`, `DateTime? LastGeneratedAt` |
| `ApiKey` | `Name`, `string KeyHash`, `string Prefix`, `Guid CreatedByUserId`, `DateTime CreatedAt`, `DateTime? RevokedAt`, `DateTime? LastUsedAt` |
| `Webhook` | `Name`, `string Url`, `string SecretHash`, `string EventsCsv`, `bool IsActive` |
| `WebhookDelivery` | `WebhookId`, `string EventType`, `string PayloadJson`, `int? StatusCode`, `bool Success`, `DateTime AttemptedAt` |
| `SavedView` | `Guid UserId`, `string Name`, `string FiltersJson`, `bool IsShared` |

New enums: `AuditCampaignStatus(Draft, InProgress, Completed, Cancelled)`,
`AuditItemStatus(Pending, Found, Missing, Damaged)`,
`AssetRequestStatus(Pending, Approved, Rejected, Fulfilled)`,
`NotificationType(AssignmentDue, WarrantyExpiry, MaintenanceDue, Audit, System, Request)`,
`CustomFieldType(Text, Number, Date, Boolean, Select)`,
`WebhookEvent(AssetCreated, AssetAssigned, AssetReturned, MaintenanceReported, MaintenanceResolved, AuditCompleted)`.

## HTTP contract (all `/api`, JSON, bearer auth unless noted)

| Method | Route | Roles | Purpose |
|---|---|---|---|
| GET/POST/PUT/DELETE | `/locations`, `/departments`, `/vendors` | manager CRUD; employee GET | master data |
| GET/POST | `/custom-fields`, `/custom-fields/{id}` | SuperAdmin write | definitions; values ride on asset DTO |
| GET | `/notifications`, `/notifications/unread-count` | all | inbox |
| POST | `/notifications/{id}/read`, `/notifications/read-all` | all | mark read |
| GET/POST | `/audit-campaigns`, `/audit-campaigns/{id}` | manager | campaign CRUD/detail |
| POST | `/audit-campaigns/{id}/start`, `/complete` | manager | lifecycle |
| POST | `/audit-campaigns/{id}/count` | manager/SCANNER | `{assetTag, status, notes}` idempotent per asset |
| GET | `/audit-campaigns/{id}/report` | manager | discrepancies (CSV/XLSX via `?format=`) |
| GET/POST | `/asset-requests`, `/asset-requests/{id}/approve`, `/reject`, `/fulfill` | employee create / manager decide | approval workflow |
| POST | `/assets/{id}/transfer` | manager | `{toUserId, conditionNotes, signatureDataUrl, dueDate}` |
| POST | `/assets/{id}/dispose` | SuperAdmin | `{reason, disposedAt}` |
| GET/POST/DELETE | `/assets/{id}/files` | all read / manager write | multipart upload, max 5 MB |
| GET/POST | `/maintenance-schedules` | manager | schedule CRUD; `/{id}/generate` creates ticket |
| GET | `/reports/assets.{format}`, `/reports/audit.{format}`, `/reports/campaigns/{id}.{format}` | manager | `xlsx` or `csv` |
| GET | `/dashboard/alerts` | manager | warranty/maintenance/due-date alerts |
| GET/POST/DELETE | `/api-keys`, `/webhooks` | SuperAdmin | key issue/revoke, webhook CRUD |
| GET | `/webhooks/{id}/deliveries` | SuperAdmin | delivery log |
| GET/POST/DELETE | `/saved-views` | all | saved asset filter views |
| POST | `/auth/two-factor/enroll`, `/verify`, `/disable` | self | TOTP (RFC 6238, HMAC-SHA1) |
| GET/POST | `/auth/sso/{provider}/start`, `/callback` | anonymous/self | OIDC when configured |

## Phases and ownership

| Wave | Scope | Owner | Verification |
|---|---|---|---|
| 0 | Domain entities/enums, EF configs, DbContext, migration, interfaces, DI, Program.cs, AuditBehavior | main agent | Docker `dotnet build` + migration applied in Testcontainer |
| 1 | Application handlers/DTOs + API controllers for master data, audit campaigns, requests, transfer, disposal, notifications, files, schedules, reports, API keys/webhooks, saved views, 2FA/SSO | subagent(s) | Docker `dotnet build` |
| 2 | Infrastructure services (export, files, TOTP, webhook dispatcher, alert scanner, API-key auth) | subagent | Docker `dotnet build` |
| 3 | Frontend: types/services/hooks/queryKeys/components (F1); pages/routes/nav/i18n/PWA/theme (F2) | subagents | `npm run lint && npm run build` |
| 4 | Integration + HTTP tests, CI updates, README/docs | subagent | `dotnet test` in Docker with Testcontainers |
| 5 | Final integration pass, fix all build/test failures, smoke-test prod stack | main agent | full CI equivalent |

## Testing strategy

- Handler tests: `IntegrationTestBase` + unique suffix per test, `ActAs`, assert `Result` codes,
  tenant isolation (switch tenant → `NotFound`), concurrency via `Task.WhenAll`.
- HTTP tests: role gates (401/403), cross-tenant 404, multipart upload limits, export content types.
- Every migration is exercised by `MigrateAsync()` in both Testcontainers fixtures.
- CI: add new endpoints to the production smoke test; warn-as-error build; keep audits.

## Risks / what breaks if done wrong

- Adding `Disposed` without updating `UpdateAsset`/`AssignAsset`/`ReturnAsset` status invariants
  allows impossible states (Assigned + Disposed). All status transitions must go through
  `AssetStatusService` (new Application service) with a single whitelist.
- `AuditBehavior` would log signature data URLs and API keys verbatim unless redaction is extended.
- A unique active assignment index already exists; transfer must close the old assignment and
  open the new one **in one transaction**, or the index throws.
- New webhook dispatch from inside handlers can double-send on retry and leak tenant data;
  dispatch only after commit from a MediatR behavior with an idempotency key.
- Startup migrations without an advisory lock break rolling deploys with >1 API replica.
- File bytes now live in MinIO (S3-compatible) with tenant-scoped keys, pre-signed download
  URLs and ClamAV scanning. There is no byte cap; the legacy `bytea` column is migrated at
  startup by `LegacyFileUploader`. OAuth/JWT key rotation, cookie+BFF auth and Prometheus/
  Alertmanager deployment were added afterwards to close the remaining known limits.
- i18n/PWA/dark mode touch every page; do them last so they do not block backend work.
