using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// EF marks RowVersion as generated but PostgreSQL will not update a plain
    /// bytea column on its own. Without these triggers every stale UPDATE succeeds
    /// and the concurrency token is inert.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261130000001_ConcurrencyTokens")]
    public partial class ConcurrencyTokens : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION asset_tag_bd_touch_rowversion()
                RETURNS trigger AS $$
                BEGIN
                    NEW."RowVersion" := decode(md5(clock_timestamp()::text || random()::text), 'hex');
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS assets_rowversion ON "Assets";
                CREATE TRIGGER assets_rowversion
                    BEFORE UPDATE ON "Assets"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();

                DROP TRIGGER IF EXISTS assignments_rowversion ON "Assignments";
                CREATE TRIGGER assignments_rowversion
                    BEFORE UPDATE ON "Assignments"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();

                DROP TRIGGER IF EXISTS maintenance_logs_rowversion ON "MaintenanceLogs";
                CREATE TRIGGER maintenance_logs_rowversion
                    BEFORE UPDATE ON "MaintenanceLogs"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();

                DROP TRIGGER IF EXISTS audit_campaign_items_rowversion ON "AuditCampaignItems";
                CREATE TRIGGER audit_campaign_items_rowversion
                    BEFORE UPDATE ON "AuditCampaignItems"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS assets_rowversion ON "Assets";
                DROP TRIGGER IF EXISTS assignments_rowversion ON "Assignments";
                DROP TRIGGER IF EXISTS maintenance_logs_rowversion ON "MaintenanceLogs";
                DROP TRIGGER IF EXISTS audit_campaign_items_rowversion ON "AuditCampaignItems";
                DROP FUNCTION IF EXISTS asset_tag_bd_touch_rowversion();
                """);
        }
    }
}
