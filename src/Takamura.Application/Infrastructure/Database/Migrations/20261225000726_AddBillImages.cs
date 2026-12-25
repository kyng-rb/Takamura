using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261225000726_AddBillImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BillImages",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BudgetId = table.Column<int>(type: "int", nullable: false),
                BillId = table.Column<int>(type: "int", nullable: false),
                Position = table.Column<int>(type: "int", nullable: false),
                BlobKey = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                ContentType = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                Size = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastUpdateAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                LastUpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BillImages", x => x.Id);
                table.CheckConstraint("CK_BillImages_Position", "[Position] BETWEEN 1 AND 2");
                table.ForeignKey(
                    name: "FK_BillImages_Bills_BillId",
                    column: x => x.BillId,
                    principalTable: "Bills",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BillImages_Budgets_BudgetId",
                    column: x => x.BudgetId,
                    principalTable: "Budgets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_BillImages_BillId_Position",
            table: "BillImages",
            columns: new[] { "BillId", "Position" },
            unique: true,
            filter: "[Status] <> 'Deleted'");

        migrationBuilder.CreateIndex(
            name: "IX_BillImages_BlobKey",
            table: "BillImages",
            column: "BlobKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BillImages_BudgetId",
            table: "BillImages",
            column: "BudgetId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "BillImages");
    }
}
