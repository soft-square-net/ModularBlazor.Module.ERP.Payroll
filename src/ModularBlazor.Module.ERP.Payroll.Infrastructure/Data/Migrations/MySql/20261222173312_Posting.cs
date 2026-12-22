using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class Posting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                table: "erp_payroll_payroll_runs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                table: "erp_payroll_payroll_runs",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                table: "erp_payroll_payroll_runs",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                table: "erp_payroll_payroll_runs",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                table: "erp_payroll_payroll_runs",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                table: "erp_payroll_payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                table: "erp_payroll_payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                table: "erp_payroll_payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                table: "erp_payroll_payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                table: "erp_payroll_payroll_runs");
        }
    }
}
