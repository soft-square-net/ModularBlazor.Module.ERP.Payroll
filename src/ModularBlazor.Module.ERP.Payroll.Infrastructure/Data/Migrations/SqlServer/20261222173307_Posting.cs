using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Posting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                schema: "erp_payroll",
                table: "payroll_runs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                schema: "erp_payroll",
                table: "payroll_runs",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                schema: "erp_payroll",
                table: "payroll_runs",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                schema: "erp_payroll",
                table: "payroll_runs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                schema: "erp_payroll",
                table: "payroll_runs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                schema: "erp_payroll",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                schema: "erp_payroll",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                schema: "erp_payroll",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                schema: "erp_payroll",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                schema: "erp_payroll",
                table: "payroll_runs");
        }
    }
}
