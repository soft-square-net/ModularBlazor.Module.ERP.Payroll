using ModularBlazor.Module.ERP.Payroll.UseCases.Rules;

namespace ModularBlazor.Module.ERP.Payroll.Web.Endpoints;

/// <summary>The social insurance and income tax tables of a company: rows with a start date.</summary>
public static class RulesEndpoints
{
    public sealed record InsuranceEdit(int? Version, InsuranceRuleInput Input);
    public sealed record TaxEdit(int? Version, TaxRuleInput Input);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/insurance", ListInsuranceAsync).RequirePermission(PayrollPermissions.RulesRead).WithName("Payroll_ListInsuranceRules");
        group.MapPut("/{company}/insurance/{effectiveFrom}", SaveInsuranceAsync).RequirePermission(PayrollPermissions.RulesWrite).WithName("Payroll_SaveInsuranceRule");
        group.MapDelete("/{company}/insurance/{effectiveFrom}", DeleteInsuranceAsync).RequirePermission(PayrollPermissions.RulesWrite).WithName("Payroll_DeleteInsuranceRule");
        group.MapGet("/{company}/tax", ListTaxAsync).RequirePermission(PayrollPermissions.RulesRead).WithName("Payroll_ListTaxRules");
        group.MapPut("/{company}/tax/{effectiveFrom}", SaveTaxAsync).RequirePermission(PayrollPermissions.RulesWrite).WithName("Payroll_SaveTaxRule");
        group.MapDelete("/{company}/tax/{effectiveFrom}", DeleteTaxAsync).RequirePermission(PayrollPermissions.RulesWrite).WithName("Payroll_DeleteTaxRule");
    }

    private static async Task<Results<Ok<IReadOnlyList<InsuranceRuleDto>>, ProblemHttpResult>> ListInsuranceAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListInsuranceRulesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<InsuranceRuleDto>, ProblemHttpResult>> SaveInsuranceAsync(string company, DateOnly effectiveFrom, InsuranceEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SaveInsuranceRuleCommand(company, effectiveFrom, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteInsuranceAsync(string company, DateOnly effectiveFrom, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteInsuranceRuleCommand(company, effectiveFrom), ct)).ToNoContentResult();

    private static async Task<Results<Ok<IReadOnlyList<TaxRuleDto>>, ProblemHttpResult>> ListTaxAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListTaxRulesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<TaxRuleDto>, ProblemHttpResult>> SaveTaxAsync(string company, DateOnly effectiveFrom, TaxEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SaveTaxRuleCommand(company, effectiveFrom, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteTaxAsync(string company, DateOnly effectiveFrom, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteTaxRuleCommand(company, effectiveFrom), ct)).ToNoContentResult();
}
