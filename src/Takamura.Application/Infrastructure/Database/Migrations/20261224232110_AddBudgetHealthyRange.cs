using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261224232110_AddBudgetHealthyRange : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "HealthyRangePercent",
            table: "Budgets",
            type: "int",
            nullable: false,
            defaultValue: 2);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "HealthyRangePercent",
            table: "Budgets");
    }
}
