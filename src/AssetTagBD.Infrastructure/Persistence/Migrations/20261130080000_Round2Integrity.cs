using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <summary>Repairs data left by earlier builds and closes duplicate-ticket races.</summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261130080000_Round2Integrity")]
    public partial class Round2Integrity : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "WebhookDeliveries"
                SET "OutboxMessageId" = gen_random_uuid()
                WHERE "OutboxMessageId" = '00000000-0000-0000-0000-000000000000';

                DELETE FROM "Notifications" a USING "Notifications" b
                WHERE a."Id" < b."Id"
                  AND a."TenantId" = b."TenantId" AND a."Type" = b."Type"
                  AND a."EntityType" = b."EntityType" AND a."EntityId" = b."EntityId";

                -- Older builds allowed duplicate open tickets per schedule:
                -- keep the newest and resolve the rest before indexing.
                UPDATE "MaintenanceLogs"
                SET "Status" = 3, "ResolvedAt" = now()
                WHERE "ScheduleId" IS NOT NULL AND "Status" <> 3
                  AND "Id" NOT IN (
                    SELECT DISTINCT ON ("ScheduleId") "Id"
                    FROM "MaintenanceLogs"
                    WHERE "ScheduleId" IS NOT NULL AND "Status" <> 3
                    ORDER BY "ScheduleId", "CreatedAt" DESC, "Id" DESC);

                -- A schedule can have only one open ticket, even across workers.
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_MaintenanceLogs_ScheduleId_Active"
                    ON "MaintenanceLogs" ("ScheduleId")
                    WHERE "ScheduleId" IS NOT NULL AND "Status" <> 3;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS "IX_MaintenanceLogs_ScheduleId_Active";
                """);
        }
    }
}
