using Carter;
using ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Payroll.Web;

public sealed class PayrollRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        // One tag keeps one typed client (PayrollClient) for the module.
        SetupEndpoints.Map(app.MapGroup("/setup").WithTags("Payroll").AddEndpointFilter<PayrollProblemsFilter>());
        RulesEndpoints.Map(app.MapGroup("/rules").WithTags("Payroll").AddEndpointFilter<PayrollProblemsFilter>());
        RunEndpoints.Map(app.MapGroup("/runs").WithTags("Payroll").AddEndpointFilter<PayrollProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Payroll").AddEndpointFilter<PayrollProblemsFilter>());
        PayEndpoints.Map(app.MapGroup("/pay").WithTags("Payroll").AddEndpointFilter<PayrollProblemsFilter>());
    }
}
