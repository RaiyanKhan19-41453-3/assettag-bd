using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseMinioObjectStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                table: "AssetFiles",
                type: "bytea",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "bytea");

            migrationBuilder.AddColumn<string>(
                name: "ObjectKey",
                table: "AssetFiles",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            // Backfill before enforcing uniqueness. Without this, an upgraded
            // database with two legacy attachments fails with 23505 and the
            // API crashloops during startup migration.
            migrationBuilder.Sql("""
                UPDATE "AssetFiles"
                SET "ObjectKey" = 'legacy/' || "Id"::text
                WHERE "ObjectKey" IS NULL OR "ObjectKey" = '';
                """);

            migrationBuilder.AlterColumn<string>(
                name: "ObjectKey",
                table: "AssetFiles",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssetFiles_ObjectKey",
                table: "AssetFiles",
                column: "ObjectKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AssetFiles_ObjectKey",
                table: "AssetFiles");

            migrationBuilder.DropColumn(
                name: "ObjectKey",
                table: "AssetFiles");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                table: "AssetFiles",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldNullable: true);
        }
    }
}
