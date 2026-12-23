using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Payroll.Web.Configurations;

namespace ModularBlazor.Module.ERP.Payroll.Web;

public sealed class PayrollModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-payroll", "Payroll", "0.2.0", "erp-payroll")
    {
        Description = "ERP payroll: salary components and structures, and each employee's dated pay. The Egypt insurance and tax rules, payroll runs and payslips follow. Pay lives only here, never in HR.",
        DefaultSettings = new Dictionary<string, string?> { ["Payroll:ApiBaseUrl"] = "" },
        Permissions = PayrollPermissions.All,
        Subscriptions = PayrollEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
