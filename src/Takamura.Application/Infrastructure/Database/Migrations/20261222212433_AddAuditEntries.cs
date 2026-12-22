using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261222212433_AddAuditEntries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditEntries",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: true),
                Entity = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                EntityId = table.Column<int>(type: "int", nullable: false),
                Action = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                UserId = table.Column<int>(type: "int", nullable: true),
                At = table.Column<DateTime>(type: "datetime2", nullable: false),
                Changes = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_AuditEntries_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AuditEntries_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_BudgetId_Entity_EntityId",
            table: "AuditEntries",
            columns: new[] { "BudgetId", "Entity", "EntityId" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_BudgetId_Id",
            table: "AuditEntries",
            columns: new[] { "BudgetId", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_UserId",
            table: "AuditEntries",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuditEntries");
    }
}
