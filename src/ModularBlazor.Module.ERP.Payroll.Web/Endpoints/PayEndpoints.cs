using ModularBlazor.Module.ERP.Payroll.UseCases.Employees;
using ModularBlazor.Module.ERP.Payroll.UseCases.Pay;

namespace ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

/// <summary>The employees payroll knows (from HR) and each one's dated pay.</summary>
public static class PayEndpoints
{
    public sealed record PayEdit(int? Version, PayInput Input);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/employees", ListEmployeesAsync).RequirePermission(PayrollPermissions.PayRead).WithName("Payroll_ListEmployees");
        group.MapGet("/{company}/{employee}", ListPayAsync).RequirePermission(PayrollPermissions.PayRead).WithName("Payroll_ListPay");
        group.MapGet("/{company}/{employee}/breakdown", BreakdownAsync).RequirePermission(PayrollPermissions.PayRead).WithName("Payroll_GetPayBreakdown");
        group.MapPut("/{company}/{employee}/{effectiveFrom}", SaveAsync).RequirePermission(PayrollPermissions.PayWrite).WithName("Payroll_SavePay");
        group.MapDelete("/{company}/{employee}/{effectiveFrom}", DeleteAsync).RequirePermission(PayrollPermissions.PayWrite).WithName("Payroll_DeletePay");
    }

    private static async Task<Ok<IReadOnlyList<PayrollEmployeeDto>>> ListEmployeesAsync(string company, ISender sender, CancellationToken ct, string? search = null) =>
        TypedResults.Ok(await sender.Send(new ListPayrollEmployeesQuery(company, search), ct));

    private static async Task<Results<Ok<IReadOnlyList<EmployeePayDto>>, ProblemHttpResult>> ListPayAsync(string company, string employee, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListPayQuery(company, employee), ct)).ToOkResult();

    private static async Task<Results<Ok<PayBreakdownDto>, ProblemHttpResult>> BreakdownAsync(string company, string employee, ISender sender, CancellationToken ct, DateOnly? on = null) =>
        (await sender.Send(new GetPayBreakdownQuery(company, employee, on), ct)).ToOkResult();

    private static async Task<Results<Ok<EmployeePayDto>, ProblemHttpResult>> SaveAsync(
        string company, string employee, DateOnly effectiveFrom, PayEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SavePayCommand(company, employee, effectiveFrom, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, string employee, DateOnly effectiveFrom, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeletePayCommand(company, employee, effectiveFrom), ct)).ToNoContentResult();
}
