using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

namespace ModularBlazor.Module.ERP.Payroll.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_payroll" in each tenant's database (table prefix on engines without schemas).
/// The platform's <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the
/// tenant on save and dispatches domain events. The entity mappings are the <c>IEntityTypeConfiguration</c> classes in
/// <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// <para><see cref="UsesIntegrationEvents"/> maps the platform's integration outbox and inbox.</para>
/// </summary>
public sealed class PayrollDbContext(DbContextOptions<PayrollDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_payroll";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<EmployeeCopy> Employees => Set<EmployeeCopy>();
    public DbSet<ContractCopy> Contracts => Set<ContractCopy>();
    public DbSet<SalaryComponent> Components => Set<SalaryComponent>();
    public DbSet<SalaryStructure> Structures => Set<SalaryStructure>();
    public DbSet<EmployeePay> Pay => Set<EmployeePay>();
    public DbSet<InsuranceRule> InsuranceRules => Set<InsuranceRule>();
    public DbSet<TaxRule> TaxRules => Set<TaxRule>();
    public DbSet<PayrollSettings> Settings => Set<PayrollSettings>();
    public DbSet<AttendanceCopy> Attendance => Set<AttendanceCopy>();
    public DbSet<PayrollRun> Runs => Set<PayrollRun>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
