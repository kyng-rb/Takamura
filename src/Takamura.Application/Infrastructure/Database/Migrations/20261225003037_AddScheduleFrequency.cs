using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takamura.Application.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class _20261225003037_AddScheduleFrequency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ScheduledBills_DayOfMonth",
            table: "ScheduledBills");

        migrationBuilder.AlterColumn<int>(
            name: "DayOfMonth",
            table: "ScheduledBills",
            type: "int",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "int");

        migrationBuilder.AddColumn<string>(
            name: "Frequency",
            table: "ScheduledBills",
            type: "varchar(20)",
            unicode: false,
            maxLength: 20,
            nullable: false,
            defaultValue: "Monthly");

        migrationBuilder.AddCheckConstraint(
            name: "CK_ScheduledBills_DayOfMonth",
            table: "ScheduledBills",
            sql: "([Frequency] = 'Monthly' AND [DayOfMonth] IS NOT NULL AND [DayOfMonth] BETWEEN 0 AND 28) OR ([Frequency] <> 'Monthly' AND [DayOfMonth] IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ScheduledBills_DayOfMonth",
            table: "ScheduledBills");

        migrationBuilder.DropColumn(
            name: "Frequency",
            table: "ScheduledBills");

        migrationBuilder.AlterColumn<int>(
            name: "DayOfMonth",
            table: "ScheduledBills",
            type: "int",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldType: "int",
            oldNullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ScheduledBills_DayOfMonth",
            table: "ScheduledBills",
            sql: "[DayOfMonth] BETWEEN 0 AND 28");
    }
}
