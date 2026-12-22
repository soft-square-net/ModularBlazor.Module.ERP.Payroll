using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Rules;

public sealed record InsuranceRuleDto(string CompanyCode, DateOnly EffectiveFrom, decimal MinWage, decimal MaxWage, decimal EmployeeRate, decimal EmployerRate, int Version)
{
    public static InsuranceRuleDto Of(InsuranceRule r) => new(r.CompanyCode, r.EffectiveFrom, r.MinWage, r.MaxWage, r.EmployeeRate, r.EmployerRate, r.Version);
}

public sealed record InsuranceRuleInput(decimal MinWage, decimal MaxWage, decimal EmployeeRate, decimal EmployerRate);

public sealed record TaxBracketDto(decimal? UpTo, decimal Rate);

public sealed record TaxRuleDto(string CompanyCode, DateOnly EffectiveFrom, decimal PersonalExemption, IReadOnlyList<TaxBracketDto> Brackets, int Version)
{
    public static TaxRuleDto Of(TaxRule r) => new(r.CompanyCode, r.EffectiveFrom, r.PersonalExemption, [.. r.Brackets.Select(b => new TaxBracketDto(b.UpTo, b.Rate))], r.Version);
}

public sealed record TaxRuleInput(decimal PersonalExemption, IReadOnlyList<TaxBracketDto>? Brackets)
{
    internal IReadOnlyList<TaxBracket> ToBrackets() => [.. (Brackets ?? []).Select(b => new TaxBracket(b.UpTo, b.Rate))];
}

public sealed record ListInsuranceRulesQuery(string Company) : IQuery<Result<IReadOnlyList<InsuranceRuleDto>>>;

public sealed class ListInsuranceRulesHandler(IReadRepository<InsuranceRule> rules, CompanyDirectory companies) : IQueryHandler<ListInsuranceRulesQuery, Result<IReadOnlyList<InsuranceRuleDto>>>
{
    public async ValueTask<Result<IReadOnlyList<InsuranceRuleDto>>> Handle(ListInsuranceRulesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<InsuranceRuleDto>>();
        return Result<IReadOnlyList<InsuranceRuleDto>>.Success([.. (await rules.ListAsync(new InsuranceRulesOfCompanySpec(company.Value.Code), ct)).Select(InsuranceRuleDto.Of)]);
    }
}

/// <param name="Version">Null to add the row of this date; the row's version to change it.</param>
public sealed record SaveInsuranceRuleCommand(string Company, DateOnly EffectiveFrom, int? Version, InsuranceRuleInput Input) : ICommand<Result<InsuranceRuleDto>>;

public sealed class SaveInsuranceRuleHandler(IRepository<InsuranceRule> rules, CompanyDirectory companies) : ICommandHandler<SaveInsuranceRuleCommand, Result<InsuranceRuleDto>>
{
    public async ValueTask<Result<InsuranceRuleDto>> Handle(SaveInsuranceRuleCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, InsuranceRuleDto>();
        var i = command.Input;
        var candidate = InsuranceRule.Create(company.Value.Code, command.EffectiveFrom, i.MinWage, i.MaxWage, i.EmployeeRate, i.EmployerRate); // only checks the numbers

        var row = await rules.FirstOrDefaultAsync(new InsuranceRuleOnDateSpec(company.Value.Code, command.EffectiveFrom), ct);
        if (row is null)
        {
            if (command.Version is not null) return Result<InsuranceRuleDto>.Conflict(Stale.NotSaved("The insurance rule"));
            row = await rules.AddAsync(candidate, ct);
        }
        else
        {
            if (row.Version != command.Version) return Result<InsuranceRuleDto>.Conflict(command.Version is null
                ? $"There is already an insurance rule from {command.EffectiveFrom:yyyy-MM-dd}: change that row, or use another date."
                : Stale.Message("The insurance rule"));
            row.Update(i.MinWage, i.MaxWage, i.EmployeeRate, i.EmployerRate);
            await rules.UpdateAsync(row, ct);
        }
        return InsuranceRuleDto.Of(row);
    }
}

public sealed record DeleteInsuranceRuleCommand(string Company, DateOnly EffectiveFrom) : ICommand<Result>;

/// <summary>Takes away a rule row that has not started yet. One in force or in the past stays: months were calculated from it.</summary>
public sealed class DeleteInsuranceRuleHandler(IRepository<InsuranceRule> rules, TimeProvider clock) : ICommandHandler<DeleteInsuranceRuleCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteInsuranceRuleCommand command, CancellationToken ct)
    {
        var row = await rules.FirstOrDefaultAsync(new InsuranceRuleOnDateSpec(command.Company.Trim().ToUpperInvariant(), command.EffectiveFrom), ct);
        if (row is null) return Result.NotFound($"There is no insurance rule from {command.EffectiveFrom:yyyy-MM-dd}.");
        if (row.EffectiveFrom <= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            return Result.Conflict("A rule that has started is kept: add a row with a later date instead.");
        await rules.DeleteAsync(row, ct);
        return Result.Success();
    }
}

public sealed record ListTaxRulesQuery(string Company) : IQuery<Result<IReadOnlyList<TaxRuleDto>>>;

public sealed class ListTaxRulesHandler(IReadRepository<TaxRule> rules, CompanyDirectory companies) : IQueryHandler<ListTaxRulesQuery, Result<IReadOnlyList<TaxRuleDto>>>
{
    public async ValueTask<Result<IReadOnlyList<TaxRuleDto>>> Handle(ListTaxRulesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<TaxRuleDto>>();
        return Result<IReadOnlyList<TaxRuleDto>>.Success([.. (await rules.ListAsync(new TaxRulesOfCompanySpec(company.Value.Code), ct)).Select(TaxRuleDto.Of)]);
    }
}

/// <param name="Version">Null to add the row of this date; the row's version to change it.</param>
public sealed record SaveTaxRuleCommand(string Company, DateOnly EffectiveFrom, int? Version, TaxRuleInput Input) : ICommand<Result<TaxRuleDto>>;

public sealed class SaveTaxRuleHandler(IRepository<TaxRule> rules, CompanyDirectory companies) : ICommandHandler<SaveTaxRuleCommand, Result<TaxRuleDto>>
{
    public async ValueTask<Result<TaxRuleDto>> Handle(SaveTaxRuleCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TaxRuleDto>();
        var brackets = command.Input.ToBrackets();
        var candidate = TaxRule.Create(company.Value.Code, command.EffectiveFrom, command.Input.PersonalExemption, brackets); // only checks the numbers

        var row = await rules.FirstOrDefaultAsync(new TaxRuleOnDateSpec(company.Value.Code, command.EffectiveFrom), ct);
        if (row is null)
        {
            if (command.Version is not null) return Result<TaxRuleDto>.Conflict(Stale.NotSaved("The tax rule"));
            row = await rules.AddAsync(candidate, ct);
        }
        else
        {
            if (row.Version != command.Version) return Result<TaxRuleDto>.Conflict(command.Version is null
                ? $"There is already a tax rule from {command.EffectiveFrom:yyyy-MM-dd}: change that row, or use another date."
                : Stale.Message("The tax rule"));
            row.Update(command.Input.PersonalExemption, brackets);
            await rules.UpdateAsync(row, ct);
        }
        return TaxRuleDto.Of(row);
    }
}

public sealed record DeleteTaxRuleCommand(string Company, DateOnly EffectiveFrom) : ICommand<Result>;

public sealed class DeleteTaxRuleHandler(IRepository<TaxRule> rules, TimeProvider clock) : ICommandHandler<DeleteTaxRuleCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteTaxRuleCommand command, CancellationToken ct)
    {
        var row = await rules.FirstOrDefaultAsync(new TaxRuleOnDateSpec(command.Company.Trim().ToUpperInvariant(), command.EffectiveFrom), ct);
        if (row is null) return Result.NotFound($"There is no tax rule from {command.EffectiveFrom:yyyy-MM-dd}.");
        if (row.EffectiveFrom <= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            return Result.Conflict("A rule that has started is kept: add a row with a later date instead.");
        await rules.DeleteAsync(row, ct);
        return Result.Success();
    }
}
