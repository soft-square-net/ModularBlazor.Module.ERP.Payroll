using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

namespace ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

/// <summary>Sends a company's booked runs again for a module that joined late.</summary>
public static class ReplayEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapPost("/{company}", ReplayAsync).RequirePermission(PayrollPermissions.Replay).WithName("Payroll_Replay");

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayCommand(company), ct)).ToOkResult();
}
