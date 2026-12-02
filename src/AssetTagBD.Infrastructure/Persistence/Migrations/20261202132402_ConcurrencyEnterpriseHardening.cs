using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConcurrencyEnterpriseHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Users",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "KioskTransactions",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION asset_tag_bd_touch_rowversion()
                RETURNS trigger AS $$
                BEGIN
                    NEW."RowVersion" := decode(md5(clock_timestamp()::text || random()::text), 'hex');
                    RETURN NEW;
                END;
                $$ LANGUAGE plpgsql;

                DROP TRIGGER IF EXISTS users_rowversion ON "Users";
                CREATE TRIGGER users_rowversion
                    BEFORE UPDATE ON "Users"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();

                DROP TRIGGER IF EXISTS kiosk_transactions_rowversion ON "KioskTransactions";
                CREATE TRIGGER kiosk_transactions_rowversion
                    BEFORE UPDATE ON "KioskTransactions"
                    FOR EACH ROW EXECUTE FUNCTION asset_tag_bd_touch_rowversion();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS users_rowversion ON "Users";
                DROP TRIGGER IF EXISTS kiosk_transactions_rowversion ON "KioskTransactions";
                """);

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "KioskTransactions");
        }
    }
}
