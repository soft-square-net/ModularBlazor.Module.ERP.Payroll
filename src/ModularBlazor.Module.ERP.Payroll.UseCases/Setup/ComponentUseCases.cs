using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

/// <summary>The words the API uses for the enums: "earning" or "deduction"; "fixed", "percent" or "formula".</summary>
public static class SalaryWords
{
    public static string Name(ComponentKind kind) => kind == ComponentKind.Deduction ? "deduction" : "earning";

    public static string Name(CalculationKind calculation) => calculation switch { CalculationKind.Percent => "percent", CalculationKind.Formula => "formula", _ => "fixed" };

    public static ComponentKind Kind(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "earning" => ComponentKind.Earning,
        "deduction" => ComponentKind.Deduction,
        _ => throw new DomainException("A component is an earning or a deduction.")
    };

    public static CalculationKind Calculation(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "fixed" => CalculationKind.Fixed,
        "percent" => CalculationKind.Percent,
        "formula" => CalculationKind.Formula,
        _ => throw new DomainException("A component is calculated as fixed, percent or formula.")
    };
}

public sealed record ComponentDto(
    string CompanyCode, string Code, string NameEn, string NameAr, string Kind, string Calculation, string? BaseComponent, decimal Percent, string? Formula,
    bool IsTaxable, bool IsInsurable, bool IsActive, int Version)
{
    public static ComponentDto Of(SalaryComponent c) => new(c.CompanyCode, c.Code, c.NameEn, c.NameAr, SalaryWords.Name(c.Kind), SalaryWords.Name(c.Calculation),
        c.BaseComponent, c.Percent, c.FormulaText, c.IsTaxable, c.IsInsurable, c.IsActive, c.Version);
}

public sealed record ComponentInput(
    string? NameEn, string? NameAr, string? Kind, string? Calculation, string? BaseComponent, decimal Percent, string? Formula, bool IsTaxable, bool IsInsurable)
{
    internal ComponentDetails ToDetails() => new(NameEn, NameAr, SalaryWords.Kind(Kind), SalaryWords.Calculation(Calculation), BaseComponent, Percent, Formula, IsTaxable, IsInsurable);
}

public sealed record ListComponentsQuery(string Company) : IQuery<Result<IReadOnlyList<ComponentDto>>>;

public sealed class ListComponentsHandler(IReadRepository<SalaryComponent> components, CompanyDirectory companies) : IQueryHandler<ListComponentsQuery, Result<IReadOnlyList<ComponentDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ComponentDto>>> Handle(ListComponentsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<ComponentDto>>();
        return Result<IReadOnlyList<ComponentDto>>.Success([.. (await components.ListAsync(new ComponentsOfCompanySpec(company.Value.Code), ct)).Select(ComponentDto.Of)]);
    }
}

public sealed record CreateComponentCommand(string Company, string Code, ComponentInput Input) : ICommand<Result<ComponentDto>>;

public sealed class CreateComponentHandler(IRepository<SalaryComponent> components, CompanyDirectory companies) : ICommandHandler<CreateComponentCommand, Result<ComponentDto>>
{
    public async ValueTask<Result<ComponentDto>> Handle(CreateComponentCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ComponentDto>();
        var component = SalaryComponent.Create(company.Value.Code, command.Code, command.Input.ToDetails());
        if (await components.FirstOrDefaultAsync(new ComponentByCodeSpec(component.CompanyCode, component.Code), ct) is not null)
            return Result<ComponentDto>.Conflict($"The component {component.Code} already exists in {component.CompanyCode}.");
        await components.AddAsync(component, ct);
        return ComponentDto.Of(component);
    }
}

public sealed record UpdateComponentCommand(string Company, string Code, int Version, ComponentInput Input, bool IsActive) : ICommand<Result<ComponentDto>>;

/// <summary>Changes a component, unless a salary structure that uses it would then no longer work (a circle, or a component it needs gone).</summary>
public sealed class UpdateComponentHandler(IRepository<SalaryComponent> components, IReadRepository<SalaryStructure> structures) : ICommandHandler<UpdateComponentCommand, Result<ComponentDto>>
{
    public async ValueTask<Result<ComponentDto>> Handle(UpdateComponentCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var code = command.Code.Trim().ToUpperInvariant();
        var component = await components.FirstOrDefaultAsync(new ComponentByCodeSpec(company, code), ct);
        if (component is null) return Result<ComponentDto>.NotFound($"There is no component {command.Code} in {command.Company}.");
        if (component.Version != command.Version) return Result<ComponentDto>.Conflict(Stale.Message($"The component {code}"));

        var details = command.Input.ToDetails();
        var candidate = SalaryComponent.Create(company, code, details); // a stand-in that only checks the new details
        var all = (await components.ListAsync(new ComponentsOfCompanySpec(company), ct)).Select(c => c.Code == code ? candidate : c).ToDictionary(c => c.Code);
        foreach (var structure in await structures.ListAsync(new StructuresOfCompanySpec(company), ct))
        {
            if (structure.Lines.All(l => l.ComponentCode != code)) continue;
            try
            {
                PayCalculator.Order([.. structure.Lines.Select(l => all[l.ComponentCode])]);
            }
            catch (DomainException ex)
            {
                return Result<ComponentDto>.Conflict($"The structure {structure.Code} would no longer work: {ex.Message}");
            }
        }

        component.Update(details, command.IsActive);
        await components.UpdateAsync(component, ct);
        return ComponentDto.Of(component);
    }
}
