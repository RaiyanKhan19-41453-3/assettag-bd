using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EscalationPolicyIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EscalationRecords_TenantId_EntityType_EntityId_Level",
                table: "EscalationRecords");

            migrationBuilder.AddColumn<Guid>(
                name: "EscalationPolicyId",
                table: "EscalationRecords",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_EscalationRecords_TenantId_EntityType_EntityId_Level_Escala~",
                table: "EscalationRecords",
                columns: new[] { "TenantId", "EntityType", "EntityId", "Level", "EscalationPolicyId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EscalationRecords_TenantId_EntityType_EntityId_Level_Escala~",
                table: "EscalationRecords");

            migrationBuilder.DropColumn(
                name: "EscalationPolicyId",
                table: "EscalationRecords");

            migrationBuilder.CreateIndex(
                name: "IX_EscalationRecords_TenantId_EntityType_EntityId_Level",
                table: "EscalationRecords",
                columns: new[] { "TenantId", "EntityType", "EntityId", "Level" },
                unique: true);
        }
    }
}
