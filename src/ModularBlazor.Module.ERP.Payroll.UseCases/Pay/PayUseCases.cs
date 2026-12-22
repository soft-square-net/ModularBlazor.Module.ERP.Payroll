using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Pay;

public sealed record PayAmountDto(string ComponentCode, decimal Amount);

public sealed record EmployeePayDto(string CompanyCode, string EmployeeNumber, DateOnly EffectiveFrom, string StructureCode, IReadOnlyList<PayAmountDto> Amounts, bool IsInsured, int Version)
{
    public static EmployeePayDto Of(EmployeePay p) => new(p.CompanyCode, p.EmployeeNumber, p.EffectiveFrom, p.StructureCode, [.. p.Amounts.Select(a => new PayAmountDto(a.ComponentCode, a.Amount))], p.IsInsured, p.Version);
}

/// <param name="IsInsured">Whether social insurance is taken from this date on; true when left out.</param>
public sealed record PayInput(string? StructureCode, IReadOnlyList<PayAmountDto>? Amounts, bool IsInsured = true)
{
    internal IReadOnlyList<PayAmount> ToAmounts() => [.. (Amounts ?? []).Select(a => new PayAmount(a.ComponentCode, a.Amount))];
}

public sealed record PayLineDto(string Code, string NameEn, string NameAr, string Kind, decimal Amount, bool IsTaxable, bool IsInsurable);

/// <summary>
/// An employee's pay for a month. <c>Net</c> is before the statutory deductions. The insurance and tax fields are empty when the company has no rule in force on that day
/// (a rule table is entered by the accountant); <c>NetPay</c> is what is left after them, and is empty unless both are known.
/// </summary>
public sealed record PayBreakdownDto(
    string CompanyCode, string EmployeeNumber, string Currency, DateOnly EffectiveFrom, string StructureCode, IReadOnlyList<PayLineDto> Lines,
    decimal Gross, decimal Taxable, decimal Insurable, decimal Deductions, decimal Net,
    bool IsInsured, decimal? InsuranceWage, decimal? EmployeeInsurance, decimal? EmployerInsurance, decimal? IncomeTax, decimal? NetPay, DateOnly? InsuranceRuleFrom, DateOnly? TaxRuleFrom);

internal static class PayChecks
{
    /// <summary>The components of a structure, in its order, with the amounts the pay sets; works the pay out to prove it can be.</summary>
    public static async Task<(PayBreakdown? Breakdown, ValidationError? Problem)> TryCalculateAsync(
        IReadRepository<SalaryStructure> structures, IReadRepository<SalaryComponent> components, string company, string structureCode, IReadOnlyList<PayAmount> amounts, bool requireActive, CancellationToken ct)
    {
        var structure = await structures.FirstOrDefaultAsync(new StructureByCodeSpec(company, structureCode.Trim().ToUpperInvariant()), ct);
        if (structure is null) return (null, new ValidationError("structureCode", $"There is no structure {structureCode} in {company}."));
        if (requireActive && !structure.IsActive) return (null, new ValidationError("structureCode", $"The structure {structure.Code} is not active."));
        var all = (await components.ListAsync(new ComponentsOfCompanySpec(company), ct)).ToDictionary(c => c.Code);
        var used = new List<SalaryComponent>();
        foreach (var line in structure.Lines)
        {
            if (!all.TryGetValue(line.ComponentCode, out var component)) return (null, new ValidationError("structureCode", $"The structure uses {line.ComponentCode}, which no longer exists."));
            used.Add(component);
        }
        foreach (var amount in amounts)
        {
            var code = amount.ComponentCode.Trim().ToUpperInvariant();
            if (used.FirstOrDefault(c => c.Code == code) is not { Calculation: CalculationKind.Fixed })
                return (null, new ValidationError("amounts", $"{code} is not a fixed component of the structure {structure.Code}."));
        }
        try
        {
            var set = amounts.ToDictionary(a => a.ComponentCode.Trim().ToUpperInvariant(), a => a.Amount);
            var defaults = structure.Lines.ToDictionary(l => l.ComponentCode, l => l.DefaultAmount);
            return (PayCalculator.Calculate(used, code => set.TryGetValue(code, out var amount) ? amount : defaults.GetValueOrDefault(code)), null);
        }
        catch (DomainException ex)
        {
            return (null, new ValidationError("amounts", ex.Message));
        }
    }

    public static ValidationError? CheckEmployment(EmployeeCopy employee, DateOnly from)
    {
        if (from < employee.HireDate) return new ValidationError("effectiveFrom", $"Pay cannot start before the hire date, {employee.HireDate:yyyy-MM-dd}.");
        if (employee.LeftOn is { } left && from > left) return new ValidationError("effectiveFrom", $"The employee left on {left:yyyy-MM-dd}.");
        return null;
    }
}

public sealed record ListPayQuery(string Company, string Employee) : IQuery<Result<IReadOnlyList<EmployeePayDto>>>;

public sealed class ListPayHandler(IReadRepository<EmployeeCopy> employees, IReadRepository<EmployeePay> pay) : IQueryHandler<ListPayQuery, Result<IReadOnlyList<EmployeePayDto>>>
{
    public async ValueTask<Result<IReadOnlyList<EmployeePayDto>>> Handle(ListPayQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var number = query.Employee.Trim().ToUpperInvariant();
        if (await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, number), ct) is null)
            return Result<IReadOnlyList<EmployeePayDto>>.NotFound($"Payroll does not know an employee {query.Employee} in {query.Company}.");
        return Result<IReadOnlyList<EmployeePayDto>>.Success([.. (await pay.ListAsync(new PayOfEmployeeSpec(company, number), ct)).Select(EmployeePayDto.Of)]);
    }
}

/// <param name="Version">Null to add the row of this date; the row's version to change it.</param>
public sealed record SavePayCommand(string Company, string Employee, DateOnly EffectiveFrom, int? Version, PayInput Input) : ICommand<Result<EmployeePayDto>>;

public sealed class SavePayHandler(
    IReadRepository<EmployeeCopy> employees, IRepository<EmployeePay> pay, IReadRepository<SalaryStructure> structures, IReadRepository<SalaryComponent> components)
    : ICommandHandler<SavePayCommand, Result<EmployeePayDto>>
{
    public async ValueTask<Result<EmployeePayDto>> Handle(SavePayCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var number = command.Employee.Trim().ToUpperInvariant();
        var employee = await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, number), ct);
        if (employee is null) return Result<EmployeePayDto>.NotFound($"Payroll does not know an employee {command.Employee} in {command.Company}.");
        if (PayChecks.CheckEmployment(employee, command.EffectiveFrom) is { } employment) return Result<EmployeePayDto>.Invalid(employment);

        var amounts = command.Input.ToAmounts();
        var candidate = EmployeePay.Create(company, number, command.EffectiveFrom, command.Input.StructureCode ?? "", amounts, command.Input.IsInsured); // only checks the numbers
        var (_, problem) = await PayChecks.TryCalculateAsync(structures, components, company, candidate.StructureCode, candidate.Amounts, requireActive: true, ct);
        if (problem is not null) return Result<EmployeePayDto>.Invalid(problem);

        var row = await pay.FirstOrDefaultAsync(new PayOnDateSpec(company, number, command.EffectiveFrom), ct);
        if (row is null)
        {
            if (command.Version is not null) return Result<EmployeePayDto>.Conflict(Stale.NotSaved("The pay"));
            row = await pay.AddAsync(candidate, ct);
        }
        else
        {
            if (row.Version != command.Version) return Result<EmployeePayDto>.Conflict(command.Version is null
                ? $"There is already pay from {command.EffectiveFrom:yyyy-MM-dd}: change that row, or use another date."
                : Stale.Message("The pay"));
            row.Update(candidate.StructureCode, candidate.Amounts, candidate.IsInsured);
            await pay.UpdateAsync(row, ct);
        }
        return EmployeePayDto.Of(row);
    }
}

public sealed record DeletePayCommand(string Company, string Employee, DateOnly EffectiveFrom) : ICommand<Result>;

/// <summary>Takes away a row that has not started yet (a mistake, or a raise that was cancelled). A row in force or in the past stays: past months were calculated from it.</summary>
public sealed class DeletePayHandler(IRepository<EmployeePay> pay, TimeProvider clock) : ICommandHandler<DeletePayCommand, Result>
{
    public async ValueTask<Result> Handle(DeletePayCommand command, CancellationToken ct)
    {
        var row = await pay.FirstOrDefaultAsync(new PayOnDateSpec(command.Company.Trim().ToUpperInvariant(), command.Employee.Trim().ToUpperInvariant(), command.EffectiveFrom), ct);
        if (row is null) return Result.NotFound($"There is no pay from {command.EffectiveFrom:yyyy-MM-dd}.");
        if (row.EffectiveFrom <= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            return Result.Conflict("Pay that has started is kept: add a row with a later date instead.");
        await pay.DeleteAsync(row, ct);
        return Result.Success();
    }
}

public sealed record GetPayBreakdownQuery(string Company, string Employee, DateOnly? On) : IQuery<Result<PayBreakdownDto>>;

public sealed class GetPayBreakdownHandler(
    IReadRepository<EmployeeCopy> employees, IReadRepository<EmployeePay> pay, IReadRepository<SalaryStructure> structures, IReadRepository<SalaryComponent> components,
    IReadRepository<InsuranceRule> insuranceRules, IReadRepository<TaxRule> taxRules, CompanyDirectory companies, TimeProvider clock) : IQueryHandler<GetPayBreakdownQuery, Result<PayBreakdownDto>>
{
    public async ValueTask<Result<PayBreakdownDto>> Handle(GetPayBreakdownQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PayBreakdownDto>();
        var number = query.Employee.Trim().ToUpperInvariant();
        if (await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company.Value.Code, number), ct) is null)
            return Result<PayBreakdownDto>.NotFound($"Payroll does not know an employee {query.Employee} in {query.Company}.");

        var day = query.On ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var row = (await pay.ListAsync(new PayOfEmployeeSpec(company.Value.Code, number), ct)).FirstOrDefault(p => p.EffectiveFrom <= day);
        if (row is null) return Result<PayBreakdownDto>.NotFound($"{number} has no pay set on {day:yyyy-MM-dd}.");

        var (breakdown, problem) = await PayChecks.TryCalculateAsync(structures, components, company.Value.Code, row.StructureCode, row.Amounts, requireActive: false, ct);
        if (breakdown is null) return Result<PayBreakdownDto>.Invalid(problem!);

        var insuranceRule = (await insuranceRules.ListAsync(new InsuranceRulesOfCompanySpec(company.Value.Code), ct)).FirstOrDefault(r => r.EffectiveFrom <= day);
        var taxRule = (await taxRules.ListAsync(new TaxRulesOfCompanySpec(company.Value.Code), ct)).FirstOrDefault(r => r.EffectiveFrom <= day);
        // Without a rule, insurance is unknown (empty), except when none is due anyway; tax needs the insurance to be known.
        InsuranceAmounts? insurance = insuranceRule is not null
            ? StatutoryCalculator.Insurance(insuranceRule, breakdown.Insurable, row.IsInsured)
            : !row.IsInsured || breakdown.Insurable <= 0 ? new InsuranceAmounts(0, 0, 0) : null;
        decimal? tax = taxRule is not null && insurance is not null ? StatutoryCalculator.MonthlyTax(taxRule, breakdown.Taxable, insurance.Employee) : null;
        decimal? netPay = insurance is not null && tax is not null ? breakdown.Net - insurance.Employee - tax : null;

        return new PayBreakdownDto(company.Value.Code, number, company.Value.BaseCurrency, row.EffectiveFrom, row.StructureCode,
            [.. breakdown.Lines.Select(l => new PayLineDto(l.Code, l.NameEn, l.NameAr, SalaryWords.Name(l.Kind), l.Amount, l.IsTaxable, l.IsInsurable))],
            breakdown.Gross, breakdown.Taxable, breakdown.Insurable, breakdown.Deductions, breakdown.Net,
            row.IsInsured, insurance?.Wage, insurance?.Employee, insurance?.Employer, tax, netPay, insuranceRule?.EffectiveFrom, taxRule?.EffectiveFrom);
    }
}
