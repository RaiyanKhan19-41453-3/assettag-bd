using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnterpriseDbInvariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- Active assignments require an active employee in the same tenant.
                CREATE OR REPLACE FUNCTION asset_tag_bd_assignment_active_assignee()
                RETURNS trigger AS $$
                BEGIN
                    IF NEW."ReturnedDate" IS NULL THEN
                        IF NOT EXISTS (
                            SELECT 1 FROM "Users" u
                            WHERE u."Id" = NEW."AssignedToUserId"
                              AND u."TenantId" = NEW."TenantId"
                              AND u."IsActive" = true
                              AND u."Role" = 3 /* UserRole.Employee */
                        ) THEN
                            RAISE EXCEPTION 'AssignedToUser must be an active employee in the same tenant';
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS assignment_active_assignee ON "Assignments";
                CREATE TRIGGER assignment_active_assignee
                    BEFORE INSERT OR UPDATE OF "AssignedToUserId", "ReturnedDate", "TenantId" ON "Assignments"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_assignment_active_assignee();

                -- Prevent losing the last active SuperAdmin; serializes concurrent admin changes.
                CREATE OR REPLACE FUNCTION asset_tag_bd_preserve_last_superadmin()
                RETURNS trigger AS $$
                DECLARE
                    remaining integer;
                BEGIN
                    PERFORM pg_advisory_xact_lock(hashtext('asset_tag_bd:' || OLD."TenantId"::text || ':superadmins'));

                    IF TG_OP = 'UPDATE' THEN
                        IF OLD."Role" = 1 AND OLD."IsActive" = true THEN
                            IF NOT (NEW."Role" = 1 AND NEW."IsActive" = true AND NEW."TenantId" = OLD."TenantId" AND NEW."Id" = OLD."Id") THEN
                                SELECT count(*) INTO remaining
                                FROM "Users"
                                WHERE "TenantId" = OLD."TenantId"
                                  AND "Role" = 1
                                  AND "IsActive" = true
                                  AND "Id" <> OLD."Id";
                                IF remaining < 1 THEN
                                    RAISE EXCEPTION 'Cannot remove last active SuperAdmin';
                                END IF;
                            END IF;
                        END IF;
                        RETURN NEW;
                    ELSIF TG_OP = 'DELETE' THEN
                        IF OLD."Role" = 1 AND OLD."IsActive" = true THEN
                            SELECT count(*) INTO remaining
                            FROM "Users"
                            WHERE "TenantId" = OLD."TenantId"
                              AND "Role" = 1
                              AND "IsActive" = true
                              AND "Id" <> OLD."Id";
                            IF remaining < 1 THEN
                                RAISE EXCEPTION 'Cannot remove last active SuperAdmin';
                            END IF;
                        END IF;
                        RETURN OLD;
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS users_preserve_last_superadmin ON "Users";
                CREATE TRIGGER users_preserve_last_superadmin
                    BEFORE UPDATE OR DELETE ON "Users"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_preserve_last_superadmin();

                -- Deactivated users cannot remain the active assignee.
                CREATE OR REPLACE FUNCTION asset_tag_bd_user_no_active_assignment_when_inactive()
                RETURNS trigger AS $$
                BEGIN
                    IF NEW."IsActive" = false AND OLD."IsActive" = true THEN
                        IF EXISTS (SELECT 1 FROM "Assignments" a WHERE a."AssignedToUserId" = NEW."Id" AND a."ReturnedDate" IS NULL) THEN
                            RAISE EXCEPTION 'Cannot deactivate user with active assignments';
                        END IF;
                    END IF;
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS users_no_active_assignment_when_inactive ON "Users";
                CREATE TRIGGER users_no_active_assignment_when_inactive
                    BEFORE UPDATE OF "IsActive" ON "Users"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_user_no_active_assignment_when_inactive();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS assignment_active_assignee ON "Assignments";
                DROP TRIGGER IF EXISTS users_preserve_last_superadmin ON "Users";
                DROP TRIGGER IF EXISTS users_no_active_assignment_when_inactive ON "Users";
                DROP FUNCTION IF EXISTS asset_tag_bd_assignment_active_assignee();
                DROP FUNCTION IF EXISTS asset_tag_bd_preserve_last_superadmin();
                DROP FUNCTION IF EXISTS asset_tag_bd_user_no_active_assignment_when_inactive();
                """);
        }
    }
}
