using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261222202245_AddSinkingFunds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SinkingFundTargets",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                SubCategoryId = table.Column<int>(type: "int", nullable: false),
                TargetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                StartYear = table.Column<int>(type: "int", nullable: false),
                StartMonth = table.Column<int>(type: "int", nullable: false),
                DueYear = table.Column<int>(type: "int", nullable: false),
                DueMonth = table.Column<int>(type: "int", nullable: false),
                Recurrence = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                State = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                ClosedYear = table.Column<int>(type: "int", nullable: true),
                ClosedMonth = table.Column<int>(type: "int", nullable: true),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SinkingFundTargets", x => x.Id);
                table.CheckConstraint("CK_SinkingFundTargets_TargetAmount", "[TargetAmount] > 0");
                table.ForeignKey(
                    name: "FK_SinkingFundTargets_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SinkingFundTargets_SubCategories_SubCategoryId",
                    column: x => x.SubCategoryId,
                    principalTable: "SubCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SinkingFundTargets_BudgetId",
            table: "SinkingFundTargets",
            column: "BudgetId");

        migrationBuilder.CreateIndex(
            name: "IX_SinkingFundTargets_SubCategoryId",
            table: "SinkingFundTargets",
            column: "SubCategoryId",
            unique: true,
            filter: "[State] = 'Active' AND [Status] <> 'Deleted'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SinkingFundTargets");
    }
}
