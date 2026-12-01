using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AssetTagBD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KioskAssignmentLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignmentId",
                table: "KioskTransactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_KioskTransactions_AssignmentId",
                table: "KioskTransactions",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_KioskTransactions_TenantId_AssignmentId",
                table: "KioskTransactions",
                columns: new[] { "TenantId", "AssignmentId" });

            migrationBuilder.AddForeignKey(
                name: "FK_KioskTransactions_Assignments_AssignmentId",
                table: "KioskTransactions",
                column: "AssignmentId",
                principalTable: "Assignments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KioskTransactions_Assignments_AssignmentId",
                table: "KioskTransactions");

            migrationBuilder.DropIndex(
                name: "IX_KioskTransactions_AssignmentId",
                table: "KioskTransactions");

            migrationBuilder.DropIndex(
                name: "IX_KioskTransactions_TenantId_AssignmentId",
                table: "KioskTransactions");

            migrationBuilder.DropColumn(
                name: "AssignmentId",
                table: "KioskTransactions");
        }
    }
}
