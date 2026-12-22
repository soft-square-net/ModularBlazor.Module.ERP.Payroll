using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Rules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsInsured",
                schema: "erp_payroll",
                table: "employee_pay",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "insurance_rules",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    MinWage = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxWage = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployeeRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    EmployerRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_insurance_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tax_rules",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    PersonalExemption = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tax_rule_brackets",
                schema: "erp_payroll",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UpTo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    TaxRuleId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_rule_brackets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tax_rule_brackets_tax_rules_TaxRuleId",
                        column: x => x.TaxRuleId,
                        principalSchema: "erp_payroll",
                        principalTable: "tax_rules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_insurance_rules_TenantId",
                schema: "erp_payroll",
                table: "insurance_rules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_insurance_rules_TenantId_CompanyCode_EffectiveFrom",
                schema: "erp_payroll",
                table: "insurance_rules",
                columns: new[] { "TenantId", "CompanyCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tax_rule_brackets_TaxRuleId",
                schema: "erp_payroll",
                table: "tax_rule_brackets",
                column: "TaxRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_tax_rules_TenantId",
                schema: "erp_payroll",
                table: "tax_rules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tax_rules_TenantId_CompanyCode_EffectiveFrom",
                schema: "erp_payroll",
                table: "tax_rules",
                columns: new[] { "TenantId", "CompanyCode", "EffectiveFrom" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "insurance_rules",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "tax_rule_brackets",
                schema: "erp_payroll");

            migrationBuilder.DropTable(
                name: "tax_rules",
                schema: "erp_payroll");

            migrationBuilder.DropColumn(
                name: "IsInsured",
                schema: "erp_payroll",
                table: "employee_pay");
        }
    }
}
