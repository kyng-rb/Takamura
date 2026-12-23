using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261223033649_AddCategoryIcons : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Icon",
            table: "SubCategories",
            type: "varchar(50)",
            unicode: false,
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Icon",
            table: "Categories",
            type: "varchar(50)",
            unicode: false,
            maxLength: 50,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Icon",
            table: "SubCategories");

        migrationBuilder.DropColumn(
            name: "Icon",
            table: "Categories");
    }
}
