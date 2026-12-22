using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261222190441_AddMoney : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Allocations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                SubCategoryId = table.Column<int>(type: "int", nullable: false),
                Year = table.Column<int>(type: "int", nullable: false),
                Month = table.Column<int>(type: "int", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Allocations", x => x.Id);
                table.CheckConstraint("CK_Allocations_Amount", "[Amount] > 0");
                table.ForeignKey(
                    name: "FK_Allocations_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Allocations_SubCategories_SubCategoryId",
                    column: x => x.SubCategoryId,
                    principalTable: "SubCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Bills",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Merchant = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CurrencyCode = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bills", x => x.Id);
                table.ForeignKey(
                    name: "FK_Bills_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MonthBudgets",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                Year = table.Column<int>(type: "int", nullable: false),
                Month = table.Column<int>(type: "int", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                State = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MonthBudgets", x => x.Id);
                table.CheckConstraint("CK_MonthBudgets_Amount", "[Amount] > 0");
                table.ForeignKey(
                    name: "FK_MonthBudgets_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PoolEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PoolEntries", x => x.Id);
                table.CheckConstraint("CK_PoolEntries_Amount", "[Amount] <> 0");
                table.ForeignKey(
                    name: "FK_PoolEntries_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BillLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BillId = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                SubCategoryId = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                OriginalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillLines", x => x.Id);
                table.CheckConstraint("CK_BillLines_OriginalAmount", "[OriginalAmount] > 0");
                table.ForeignKey(
                    name: "FK_BillLines_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillLines_SubCategories_SubCategoryId",
                    column: x => x.SubCategoryId,
                    principalTable: "SubCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Allocations_BudgetId_Year_Month",
            table: "Allocations",
            columns: new[] { "BudgetId", "Year", "Month" });

        migrationBuilder.CreateIndex(
            name: "IX_Allocations_SubCategoryId_Year_Month",
            table: "Allocations",
            columns: new[] { "SubCategoryId", "Year", "Month" },
            unique: true,
            filter: "[Status] <> 'Deleted'");

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_BillId_Position",
            table: "BillLines",
            columns: new[] { "BillId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BillLines_SubCategoryId",
            table: "BillLines",
            column: "SubCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Bills_BudgetId_Date",
            table: "Bills",
            columns: new[] { "BudgetId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_MonthBudgets_BudgetId_Year_Month",
            table: "MonthBudgets",
            columns: new[] { "BudgetId", "Year", "Month" },
            unique: true,
            filter: "[Status] <> 'Deleted'");

        migrationBuilder.CreateIndex(
            name: "IX_PoolEntries_BudgetId_Date",
            table: "PoolEntries",
            columns: new[] { "BudgetId", "Date" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Allocations");

        migrationBuilder.DropTable(
            name: "BillLines");

        migrationBuilder.DropTable(
            name: "MonthBudgets");

        migrationBuilder.DropTable(
            name: "PoolEntries");

        migrationBuilder.DropTable(
            name: "Bills");
    }
}
