using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Runs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "attendance",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    DaysWorked = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    AbsenceDays = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    LateMinutes = table.Column<int>(type: "integer", nullable: false),
                    OvertimeHours = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    UnpaidLeaveDays = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attendance", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payroll_runs",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    DaysInMonth = table.Column<int>(type: "integer", nullable: false),
                    HoursPerDay = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    OvertimeMultiplier = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DeductAbsence = table.Column<bool>(type: "boolean", nullable: false),
                    RequireAttendance = table.Column<bool>(type: "boolean", nullable: false),
                    RequireSecondApprover = table.Column<bool>(type: "boolean", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CalculatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ApprovedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_runs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payroll_settings",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DaysInMonth = table.Column<int>(type: "integer", nullable: false),
                    HoursPerDay = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    OvertimeMultiplier = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DeductAbsence = table.Column<bool>(type: "boolean", nullable: false),
                    RequireAttendance = table.Column<bool>(type: "boolean", nullable: false),
                    RequireSecondApprover = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "payslips",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EmployeeNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmployeeNameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EmployeeNameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StructureCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PayFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    PayVersion = table.Column<int>(type: "integer", nullable: true),
                    DaysEmployed = table.Column<int>(type: "integer", nullable: false),
                    PayableDays = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    UnpaidDays = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    OvertimeHours = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    AttendanceRevision = table.Column<int>(type: "integer", nullable: true),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Taxable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Insurable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Deductions = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    InsuranceWage = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployeeInsurance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployerInsurance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IncomeTax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Warning = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RunId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payslips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payslips_payroll_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "erp_payroll",
                        principalTable: "payroll_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payslip_lines",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsTaxable = table.Column<bool>(type: "boolean", nullable: false),
                    IsInsurable = table.Column<bool>(type: "boolean", nullable: false),
                    PayslipId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payslip_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payslip_lines_payslips_PayslipId",
                        column: x => x.PayslipId,
                        principalSchema: "erp_payroll",
                        principalTable: "payslips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_TenantId",
                schema: "erp_payroll",
                table: "attendance",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_TenantId_CompanyCode_EmployeeNumber_Year_Month",
                schema: "erp_payroll",
                table: "attendance",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_TenantId",
                schema: "erp_payroll",
                table: "payroll_runs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_TenantId_CompanyCode_Year_Month",
                schema: "erp_payroll",
                table: "payroll_runs",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_settings_TenantId",
                schema: "erp_payroll",
                table: "payroll_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_settings_TenantId_CompanyCode",
                schema: "erp_payroll",
                table: "payroll_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payslip_lines_PayslipId",
                schema: "erp_payroll",
                table: "payslip_lines",
                column: "PayslipId");

            migrationBuilder.CreateIndex(
                name: "IX_payslips_RunId_EmployeeNumber",
                schema: "erp_payroll",
                table: "payslips",
                columns: new[] { "RunId", "EmployeeNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendance",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "payroll_settings",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "payslip_lines",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "payslips",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "payroll_runs",
                schema: "erp_payroll");
        }
    }
}
