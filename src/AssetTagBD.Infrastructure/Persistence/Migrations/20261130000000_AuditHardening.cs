using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Database-level guarantees that the application cannot enforce alone:
    /// an immutable activity log, and a real changing RowVersion for campaign
    /// counts (EF marks the column generated but PostgreSQL needs a trigger).
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261130000000_AuditHardening")]
    public partial class AuditHardening : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION asset_tag_bd_audit_immutable()
                RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'Audit entries are append-only';
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS audit_entries_immutable ON "AuditEntries";
                CREATE TRIGGER audit_entries_immutable
                    BEFORE UPDATE OR DELETE ON "AuditEntries"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_audit_immutable();

                CREATE OR REPLACE FUNCTION asset_tag_bd_touch_rowversion()
                RETURNS trigger AS $$
                BEGIN
                    NEW."RowVersion" := decode(md5(clock_timestamp()::text || random()::text), 'hex');
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS audit_campaign_items_rowversion ON "AuditCampaignItems";
                CREATE TRIGGER audit_campaign_items_rowversion
                    BEFORE UPDATE ON "AuditCampaignItems"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS audit_campaign_items_rowversion ON "AuditCampaignItems";
                DROP TRIGGER IF EXISTS audit_entries_immutable ON "AuditEntries";
                DROP FUNCTION IF EXISTS asset_tag_bd_touch_rowversion();
                DROP FUNCTION IF EXISTS asset_tag_bd_audit_immutable();
                """);
        }
    }
}
