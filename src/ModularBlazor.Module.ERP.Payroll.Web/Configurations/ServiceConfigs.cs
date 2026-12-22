using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Payroll.Infrastructure;
using ModularBlazor.Module.ERP.Payroll.UseCases;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Attendance;
using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;
using ModularBlazor.Module.ERP.Payroll.UseCases.Employees;

namespace ModularBlazor.Module.ERP.Payroll.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<PayrollOptions>(settings.GetSection("Payroll"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(PayrollEvents.CompanyChanged);
        services.AddIntegrationHandler<EmployeeChangedHandler>(PayrollEvents.EmployeeChanged);
        services.AddIntegrationHandler<ContractChangedHandler>(PayrollEvents.ContractChanged);
        services.AddIntegrationHandler<AttendanceClosedHandler>(PayrollEvents.AttendanceClosed);
        services.AddIntegrationHandler<EntryPostedHandler>(PayrollEvents.EntryPosted);
        services.AddIntegrationHandler<PostingRejectedHandler>(PayrollEvents.PostingRejected);

        services.AddMediatorSourceGen();
        return services;
    }
}
