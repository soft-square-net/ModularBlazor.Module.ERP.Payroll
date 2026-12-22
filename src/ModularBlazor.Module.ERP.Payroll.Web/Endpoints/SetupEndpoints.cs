using ModularBlazor.Module.ERP.Payroll.UseCases.Employees;
using ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

namespace ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

/// <summary>Salary components and salary structures of a company.</summary>
public static class SetupEndpoints
{
    public sealed record SettingsEdit(int? Version, PayrollSettingsInput Input);
    public sealed record NewComponent(string Code, ComponentInput Input);
    public sealed record ComponentEdit(int Version, ComponentInput Input, bool IsActive);
    public sealed record NewStructure(string Code, StructureInput Input);
    public sealed record StructureEdit(int Version, StructureInput Input, bool IsActive);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/settings", GetSettingsAsync).RequirePermission(PayrollPermissions.SetupRead).WithName("Payroll_GetSettings");
        group.MapPut("/{company}/settings", SaveSettingsAsync).RequirePermission(PayrollPermissions.SetupWrite).WithName("Payroll_SaveSettings");
        group.MapGet("/{company}/components", ListComponentsAsync).RequirePermission(PayrollPermissions.SetupRead).WithName("Payroll_ListComponents");
        group.MapPost("/{company}/components", CreateComponentAsync).RequirePermission(PayrollPermissions.SetupWrite).WithName("Payroll_CreateComponent");
        group.MapPut("/{company}/components/{code}", UpdateComponentAsync).RequirePermission(PayrollPermissions.SetupWrite).WithName("Payroll_UpdateComponent");
        group.MapGet("/{company}/structures", ListStructuresAsync).RequirePermission(PayrollPermissions.SetupRead).WithName("Payroll_ListStructures");
        group.MapPost("/{company}/structures", CreateStructureAsync).RequirePermission(PayrollPermissions.SetupWrite).WithName("Payroll_CreateStructure");
        group.MapPut("/{company}/structures/{code}", UpdateStructureAsync).RequirePermission(PayrollPermissions.SetupWrite).WithName("Payroll_UpdateStructure");
    }

    private static async Task<Results<Ok<PayrollSettingsDto>, ProblemHttpResult>> GetSettingsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetPayrollSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<PayrollSettingsDto>, ProblemHttpResult>> SaveSettingsAsync(string company, SettingsEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SavePayrollSettingsCommand(company, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<ComponentDto>>, ProblemHttpResult>> ListComponentsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListComponentsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<ComponentDto>, ProblemHttpResult>> CreateComponentAsync(string company, NewComponent b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateComponentCommand(company, b.Code, b.Input), ct)).ToCreatedResult(c => $"setup/{c.CompanyCode}/components/{c.Code}");

    private static async Task<Results<Ok<ComponentDto>, ProblemHttpResult>> UpdateComponentAsync(string company, string code, ComponentEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateComponentCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<StructureDto>>, ProblemHttpResult>> ListStructuresAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListStructuresQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<StructureDto>, ProblemHttpResult>> CreateStructureAsync(string company, NewStructure b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateStructureCommand(company, b.Code, b.Input), ct)).ToCreatedResult(s => $"setup/{s.CompanyCode}/structures/{s.Code}");

    private static async Task<Results<Ok<StructureDto>, ProblemHttpResult>> UpdateStructureAsync(string company, string code, StructureEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateStructureCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();
}
