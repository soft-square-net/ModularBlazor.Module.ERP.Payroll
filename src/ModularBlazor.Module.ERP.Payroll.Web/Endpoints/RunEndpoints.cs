using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

namespace ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

/// <summary>A company's monthly payroll runs and their payslips.</summary>
public static class RunEndpoints
{
    public sealed record VersionBody(int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(PayrollPermissions.RunRead).WithName("Payroll_ListRuns");
        group.MapGet("/{company}/{year:int}/{month:int}", GetAsync).RequirePermission(PayrollPermissions.RunRead).WithName("Payroll_GetRun");
        group.MapGet("/{company}/{year:int}/{month:int}/export", ExportAsync).RequirePermission(PayrollPermissions.RunRead).WithName("Payroll_ExportRegister");
        group.MapGet("/{company}/{year:int}/{month:int}/payslips/{employee}", PayslipAsync).RequirePermission(PayrollPermissions.RunRead).WithName("Payroll_GetPayslip");
        group.MapPost("/{company}/{year:int}/{month:int}", OpenAsync).RequirePermission(PayrollPermissions.RunCalculate).WithName("Payroll_OpenRun");
        group.MapPost("/{company}/{year:int}/{month:int}/calculate", CalculateAsync).RequirePermission(PayrollPermissions.RunCalculate).WithName("Payroll_CalculateRun");
        group.MapPost("/{company}/{year:int}/{month:int}/approve", ApproveAsync).RequirePermission(PayrollPermissions.RunApprove).WithName("Payroll_ApproveRun");
        group.MapPost("/{company}/{year:int}/{month:int}/post", PostAsync).RequirePermission(PayrollPermissions.RunPost).WithName("Payroll_PostRun");
        group.MapDelete("/{company}/{year:int}/{month:int}", DeleteAsync).RequirePermission(PayrollPermissions.RunCalculate).WithName("Payroll_DeleteRun");
    }

    private static async Task<Results<Ok<IReadOnlyList<RunDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListRunsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> GetAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetRunQuery(company, year, month), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportAsync(string company, int year, int month, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportRegisterQuery(company, year, month, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<PayslipDto>, ProblemHttpResult>> PayslipAsync(string company, int year, int month, string employee, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetPayslipQuery(company, year, month, employee), ct)).ToOkResult();

    private static async Task<Results<Created<RunDto>, ProblemHttpResult>> OpenAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new OpenRunCommand(company, year, month), ct)).ToCreatedResult(r => $"runs/{r.CompanyCode}/{r.Year}/{r.Month}");

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> CalculateAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CalculateRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> ApproveAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ApproveRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<RunDto>, ProblemHttpResult>> PostAsync(string company, int year, int month, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PostRunCommand(company, year, month, b.Version), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteRunCommand(company, year, month), ct)).ToNoContentResult();
}
