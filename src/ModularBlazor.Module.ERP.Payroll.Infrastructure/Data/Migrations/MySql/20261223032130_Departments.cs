using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class Departments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DepartmentPath",
                table: "payslips",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentUnitId",
                table: "payslips",
                type: "char(36)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepartmentPath",
                table: "erp_payroll_employees",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentUnitId",
                table: "erp_payroll_employees",
                type: "char(36)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DepartmentPath",
                table: "payslips");

            migrationBuilder.DropColumn(
                name: "DepartmentUnitId",
                table: "payslips");

            migrationBuilder.DropColumn(
                name: "DepartmentPath",
                table: "erp_payroll_employees");

            migrationBuilder.DropColumn(
                name: "DepartmentUnitId",
                table: "erp_payroll_employees");
        }
    }
}
