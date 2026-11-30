using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SecurityHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OutboxMessageId",
                table: "WebhookDeliveries",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "TokenType",
                table: "PasswordResetTokens",
                type: "text",
                nullable: false,
                defaultValue: "Reset");

            // Upgrades: give each historical delivery a unique synthetic id and
            // drop duplicate notifications before creating the unique indexes.
            migrationBuilder.Sql("""
                UPDATE "WebhookDeliveries"
                SET "OutboxMessageId" = gen_random_uuid()
                WHERE "OutboxMessageId" = '00000000-0000-0000-0000-000000000000';

                DELETE FROM "Notifications" a USING "Notifications" b
                WHERE a."Id" < b."Id"
                  AND a."TenantId" = b."TenantId" AND a."Type" = b."Type"
                  AND a."EntityType" = b."EntityType" AND a."EntityId" = b."EntityId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_OutboxMessageId_WebhookId",
                table: "WebhookDeliveries",
                columns: new[] { "OutboxMessageId", "WebhookId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_TenantId_Type_EntityType_EntityId",
                table: "Notifications",
                columns: new[] { "TenantId", "Type", "EntityType", "EntityId" },
                unique: true,
                filter: "\"EntityId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveries_OutboxMessageId_WebhookId",
                table: "WebhookDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_TenantId_Type_EntityType_EntityId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "OutboxMessageId",
                table: "WebhookDeliveries");

            migrationBuilder.DropColumn(
                name: "TokenType",
                table: "PasswordResetTokens");
        }
    }
}
