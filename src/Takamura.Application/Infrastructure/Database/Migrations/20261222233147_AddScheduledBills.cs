using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261222233147_AddScheduledBills : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "ScheduledBillId",
            table: "Bills",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ScheduledBills",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                Merchant = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CurrencyCode = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false),
                DayOfMonth = table.Column<int>(type: "int", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                NextDate = table.Column<DateOnly>(type: "date", nullable: false),
                LastError = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                AuthorUserId = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledBills", x => x.Id);
                table.CheckConstraint("CK_ScheduledBills_DayOfMonth", "[DayOfMonth] BETWEEN 0 AND 28");
                table.ForeignKey(
                    name: "FK_ScheduledBills_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScheduledBills_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ScheduledBillLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ScheduledBillId = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                SubCategoryId = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                OriginalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledBillLines", x => x.Id);
                table.CheckConstraint("CK_ScheduledBillLines_OriginalAmount", "[OriginalAmount] > 0");
                table.ForeignKey(
                    name: "FK_ScheduledBillLines_ScheduledBills_ScheduledBillId",
                    column: x => x.ScheduledBillId,
                    principalTable: "ScheduledBills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScheduledBillLines_SubCategories_SubCategoryId",
                    column: x => x.SubCategoryId,
                    principalTable: "SubCategories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Bills_ScheduledBillId_Date",
            table: "Bills",
            columns: new[] { "ScheduledBillId", "Date" },
            unique: true,
            filter: "[ScheduledBillId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledBillLines_ScheduledBillId_Position",
            table: "ScheduledBillLines",
            columns: new[] { "ScheduledBillId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledBillLines_SubCategoryId",
            table: "ScheduledBillLines",
            column: "SubCategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledBills_AuthorUserId",
            table: "ScheduledBills",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledBills_BudgetId_NextDate",
            table: "ScheduledBills",
            columns: new[] { "BudgetId", "NextDate" });

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledBills_NextDate",
            table: "ScheduledBills",
            column: "NextDate");

        migrationBuilder.AddForeignKey(
            name: "FK_Bills_ScheduledBills_ScheduledBillId",
            table: "Bills",
            column: "ScheduledBillId",
            principalTable: "ScheduledBills",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Bills_ScheduledBills_ScheduledBillId",
            table: "Bills");

        migrationBuilder.DropTable(
            name: "ScheduledBillLines");

        migrationBuilder.DropTable(
            name: "ScheduledBills");

        migrationBuilder.DropIndex(
            name: "IX_Bills_ScheduledBillId_Date",
            table: "Bills");

        migrationBuilder.DropColumn(
            name: "ScheduledBillId",
            table: "Bills");
    }
}
