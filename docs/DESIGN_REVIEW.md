# Design review — what breaks when the roadmap is added blindly
> **Historical document.** Superseded by `README.md` and the current code.


This is the hostile review that drove the foundation work in `IMPLEMENTATION_PLAN.md`.
It is kept as a record of *why* those fixes came first.

## Verdict

The app is a competent single-lifecycle CRUD system with good instincts (global query filters,
hashed rotating refresh tokens, partial unique index for active assignments, fail-fast prod
config). It is not yet a multi-lifecycle workflow platform. The 20 proposed features need five
missing foundations: authoritative tenant context, optimistic concurrency, transactional
consistency with immutable audit, a real state-machine data model, and an identity/permission
system.

## Critical findings

### 1. Tenant identity is captured once from an unverified claim
`AppDbContext` stores `_currentTenantId` in its constructor from `ICurrentUserService.TenantId`;
`CurrentUserService` parses the raw `tenant_id` claim. Background workers have no HTTP context,
so filters silently return zero rows. `OnTokenValidated` checked `token_version` and tenant
activity but never compared the claim with `user.TenantId` or `user.Role`, so demotion and tenant
moves took up to 8 hours to take effect. There was no write-side guard: a forgotten `TenantId`
produced `Guid.Empty` rows invisible to every query.

**Fixed by:** tenant claim/role revalidation in `Program.cs`, `ITenantOverride` for workers,
and `AppDbContext.ApplyTenantRules()` which stamps missing tenants and rejects cross-tenant writes.

### 2. `Asset.Status` is a mutable projection of three independent facts
Active assignment, open maintenance tickets and retirement were reconciled by ad-hoc `if`
blocks in five handlers and could still be overwritten directly via `PUT /api/assets/{id}`.
Git history shows repeated reactive fixes. Adding disposal, transfer and campaign states to the
same enum would create impossible combinations.

**Fixed by:** a central `AssetStatusService` in the Application layer and explicit disposal
fields; all transitions must go through it.

### 3. No concurrency control
No `RowVersion` anywhere, despite the exception middleware already mapping
`DbUpdateConcurrencyException` → 409. Two scans/approvals silently overwrote each other.

**Fixed by:** `RowVersion` + `UpdatedAt` on mutable entities, concurrency tokens in EF configs.

### 4. Audit is a post-commit snapshot, not a trustworthy log
`AuditBehavior` wrote in a second `SaveChanges` after the handler committed; a failure there
returned 500 for a successful command. Redaction was a name-based blocklist that would happily
log `KeyHash`, signatures and TOTP secrets. `Details` had no truncation, so a long field threw
after commit. `AuditEntry` had public setters and no DB-level immutability.

**Fixed by:** allowlist redactor, 4000-char truncation, extended verb list, and a DB trigger
denying UPDATE/DELETE (see migration).

### 5. Unit-of-work boundaries were accidental
Tenant+admin creation, invites and login performed two saves with no transaction. Email was
sent *inside* a DB transaction in `ForgotPassword`. Transfer requires close-old/open-new/status/
audit atomically.

**Fixed by:** one transaction per command, `OutboxMessage` + worker for side effects.

### 6. Data-model defects
- Soft-deleted tag reuse passed validation and failed with a generic 409 because the unique
  `(TenantId, AssetTag)` index was not partial. **Fixed:** filtered index.
- All secondary indexes were single-column; no composite/FTS indexes for reports.
  **Fixed:** composite indexes added.
- `Enum.TryParse("999")` produced undefined categories; import dates were `Unspecified`.
- `AuditWriter` wrote `TenantId = Guid.Empty` for anonymous callers.
- Random v4 GUID PKs fragment under high-volume event tables (accepted trade-off for offline IDs).

### 7. Operations
Migrations+seeding ran on every startup with no lock (two replicas crashloop); `DatabaseHealthCheck`
captured a scoped DbContext in a singleton; the reset throttle was an in-process static dictionary;
`/metrics` was unauthenticated in dev; alert rules duplicated `up == 0`.

**Fixed by:** PostgreSQL advisory lock around migrations/seeding, `IServiceScopeFactory` in the
health check, and a Postgres-backed rate-limit middleware.

## Feature-order dependency

Locations/departments → cost/vendor/depreciation → request+approval → transfer and e-signature →
maintenance scheduling → inventory campaigns → notifications/reminders → photos/documents →
custom fields and Bengali i18n → barcode and saved views → export and offline PWA →
API keys/webhooks and SSO/2FA hardening.

## Accepted deviations for this iteration

- Attachments are stored as `bytea` in Postgres with a 5 MB cap instead of object storage; a
  migration path is documented.
- The offline PWA uses short-lived scan sessions rather than a BFF/cookie architecture; tokens
  remain in `localStorage` and this must be revisited before public deployment.
- SSO is scaffolded behind a configuration check rather than shipping a full OIDC rollout with
  key rotation (`kid`); the single symmetric JWT key remains a known limitation.
- The outbox worker delivers webhooks and notifications; generic email delivery beyond password
  reset is not implemented.
