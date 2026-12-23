using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Departments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DepartmentPath",
                schema: "erp_payroll",
                table: "payslips",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentUnitId",
                schema: "erp_payroll",
                table: "payslips",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepartmentPath",
                schema: "erp_payroll",
                table: "employees",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentUnitId",
                schema: "erp_payroll",
                table: "employees",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DepartmentPath",
                schema: "erp_payroll",
                table: "payslips");

            migrationBuilder.DropColumn(
                name: "DepartmentUnitId",
                schema: "erp_payroll",
                table: "payslips");

            migrationBuilder.DropColumn(
                name: "DepartmentPath",
                schema: "erp_payroll",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "DepartmentUnitId",
                schema: "erp_payroll",
                table: "employees");
        }
    }
}
