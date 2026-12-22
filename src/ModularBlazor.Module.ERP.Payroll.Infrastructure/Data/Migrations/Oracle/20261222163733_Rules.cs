using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Rules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsInsured",
                table: "erp_payroll_employee_pay",
                type: "BOOLEAN",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "erp_payroll_insurance_rules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    MinWage = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxWage = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployeeRate = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    EmployerRate = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_payroll_insurance_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_payroll_tax_rules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EffectiveFrom = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    PersonalExemption = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_payroll_tax_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tax_rule_brackets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    UpTo = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    Rate = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    TaxRuleId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_rule_brackets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tax_rule_brackets_erp_payroll_tax_rules_TaxRuleId",
                        column: x => x.TaxRuleId,
                        principalTable: "erp_payroll_tax_rules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_payroll_insurance_rules_TenantId",
                table: "erp_payroll_insurance_rules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_payroll_insurance_rules_TenantId_CompanyCode_EffectiveFrom",
                table: "erp_payroll_insurance_rules",
                columns: new[] { "TenantId", "CompanyCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_payroll_tax_rules_TenantId",
                table: "erp_payroll_tax_rules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_payroll_tax_rules_TenantId_CompanyCode_EffectiveFrom",
                table: "erp_payroll_tax_rules",
                columns: new[] { "TenantId", "CompanyCode", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tax_rule_brackets_TaxRuleId",
                table: "tax_rule_brackets",
                column: "TaxRuleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_payroll_insurance_rules");

            migrationBuilder.DropTable(
                name: "tax_rule_brackets");

            migrationBuilder.DropTable(
                name: "erp_payroll_tax_rules");

            migrationBuilder.DropColumn(
                name: "IsInsured",
                table: "erp_payroll_employee_pay");
        }
    }
}
