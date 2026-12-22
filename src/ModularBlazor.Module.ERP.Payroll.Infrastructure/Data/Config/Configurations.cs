using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Payroll.Core;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class EmployeeCopyConfiguration : IEntityTypeConfiguration<EmployeeCopy>
{
    public void Configure(EntityTypeBuilder<EmployeeCopy> employee)
    {
        employee.ToTable("employees");
        employee.Property(e => e.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        employee.Property(e => e.Number).HasMaxLength(20);
        employee.Property(e => e.NameEn).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.NameAr).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.Status).HasMaxLength(20);
        employee.HasIndex(e => new { e.TenantId, e.CompanyCode, e.Number }).IsUnique();
    }
}

public sealed class ContractCopyConfiguration : IEntityTypeConfiguration<ContractCopy>
{
    public void Configure(EntityTypeBuilder<ContractCopy> contract)
    {
        contract.ToTable("contracts");
        contract.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        contract.Property(c => c.EmployeeNumber).HasMaxLength(20);
        contract.Property(c => c.Type).HasMaxLength(20);
        contract.Property(c => c.JobTitleEn).HasMaxLength(Rules.NameMaxLength);
        contract.Property(c => c.JobTitleAr).HasMaxLength(Rules.NameMaxLength);
        contract.HasIndex(c => new { c.TenantId, c.CompanyCode, c.EmployeeNumber, c.Sequence }).IsUnique();
    }
}

public sealed class SalaryComponentConfiguration : IEntityTypeConfiguration<SalaryComponent>
{
    public void Configure(EntityTypeBuilder<SalaryComponent> component)
    {
        component.ToTable("salary_components");
        component.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        component.Property(c => c.Code).HasMaxLength(SalaryComponent.CodeMaxLength);
        component.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        component.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        component.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        component.Property(c => c.Calculation).HasConversion<string>().HasMaxLength(20);
        component.Property(c => c.BaseComponent).HasMaxLength(SalaryComponent.CodeMaxLength);
        component.Property(c => c.Percent).HasPrecision(7, 2);
        component.Property(c => c.FormulaText).HasMaxLength(Formula.MaxLength);
        component.Ignore(c => c.References);
        component.Property(c => c.Version).IsConcurrencyToken();
        component.HasIndex(c => new { c.TenantId, c.CompanyCode, c.Code }).IsUnique();
    }
}

public sealed class SalaryStructureConfiguration : IEntityTypeConfiguration<SalaryStructure>
{
    public void Configure(EntityTypeBuilder<SalaryStructure> structure)
    {
        structure.ToTable("salary_structures");
        structure.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        structure.Property(s => s.Code).HasMaxLength(SalaryStructure.CodeMaxLength);
        structure.Property(s => s.NameEn).HasMaxLength(Rules.NameMaxLength);
        structure.Property(s => s.NameAr).HasMaxLength(Rules.NameMaxLength);
        structure.Property(s => s.Version).IsConcurrencyToken();
        structure.HasIndex(s => new { s.TenantId, s.CompanyCode, s.Code }).IsUnique();
        structure.OwnsMany(s => s.Lines, line =>
        {
            line.ToTable("salary_structure_lines");
            line.WithOwner().HasForeignKey("StructureId");
            line.Property<int>("Id");
            line.HasKey("Id");
            line.Property(l => l.ComponentCode).HasMaxLength(SalaryComponent.CodeMaxLength);
            line.Property(l => l.DefaultAmount).HasPrecision(18, 2);
        });
        structure.Navigation(s => s.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class EmployeePayConfiguration : IEntityTypeConfiguration<EmployeePay>
{
    public void Configure(EntityTypeBuilder<EmployeePay> pay)
    {
        pay.ToTable("employee_pay");
        pay.Property(p => p.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        pay.Property(p => p.EmployeeNumber).HasMaxLength(20);
        pay.Property(p => p.StructureCode).HasMaxLength(SalaryStructure.CodeMaxLength);
        pay.Property(p => p.IsInsured).HasDefaultValue(true);
        pay.Property(p => p.Version).IsConcurrencyToken();
        pay.HasIndex(p => new { p.TenantId, p.CompanyCode, p.EmployeeNumber, p.EffectiveFrom }).IsUnique();
        pay.OwnsMany(p => p.Amounts, amount =>
        {
            amount.ToTable("employee_pay_amounts");
            amount.WithOwner().HasForeignKey("PayId");
            amount.Property<int>("Id");
            amount.HasKey("Id");
            amount.Property(a => a.ComponentCode).HasMaxLength(SalaryComponent.CodeMaxLength);
            amount.Property(a => a.Amount).HasPrecision(18, 2);
        });
        pay.Navigation(p => p.Amounts).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class InsuranceRuleConfiguration : IEntityTypeConfiguration<InsuranceRule>
{
    public void Configure(EntityTypeBuilder<InsuranceRule> rule)
    {
        rule.ToTable("insurance_rules");
        rule.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        rule.Property(r => r.MinWage).HasPrecision(18, 2);
        rule.Property(r => r.MaxWage).HasPrecision(18, 2);
        rule.Property(r => r.EmployeeRate).HasPrecision(5, 2);
        rule.Property(r => r.EmployerRate).HasPrecision(5, 2);
        rule.Property(r => r.Version).IsConcurrencyToken();
        rule.HasIndex(r => new { r.TenantId, r.CompanyCode, r.EffectiveFrom }).IsUnique();
    }
}

public sealed class TaxRuleConfiguration : IEntityTypeConfiguration<TaxRule>
{
    public void Configure(EntityTypeBuilder<TaxRule> rule)
    {
        rule.ToTable("tax_rules");
        rule.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        rule.Property(r => r.PersonalExemption).HasPrecision(18, 2);
        rule.Property(r => r.Version).IsConcurrencyToken();
        rule.HasIndex(r => new { r.TenantId, r.CompanyCode, r.EffectiveFrom }).IsUnique();
        rule.OwnsMany(r => r.Brackets, bracket =>
        {
            bracket.ToTable("tax_rule_brackets");
            bracket.WithOwner().HasForeignKey("TaxRuleId");
            bracket.Property<int>("Id");
            bracket.HasKey("Id");
            bracket.Property(b => b.UpTo).HasPrecision(18, 2);
            bracket.Property(b => b.Rate).HasPrecision(5, 2);
        });
        rule.Navigation(r => r.Brackets).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
