using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

public sealed record StructureLineDto(string ComponentCode, decimal? DefaultAmount);

public sealed record StructureDto(string CompanyCode, string Code, string NameEn, string NameAr, IReadOnlyList<StructureLineDto> Lines, bool IsActive, int Version)
{
    public static StructureDto Of(SalaryStructure s) => new(s.CompanyCode, s.Code, s.NameEn, s.NameAr, [.. s.Lines.Select(l => new StructureLineDto(l.ComponentCode, l.DefaultAmount))], s.IsActive, s.Version);
}

public sealed record StructureInput(string? NameEn, string? NameAr, IReadOnlyList<StructureLineDto>? Lines)
{
    internal IReadOnlyList<StructureLine> ToLines() => [.. (Lines ?? []).Select(l => new StructureLine(l.ComponentCode, l.DefaultAmount))];
}

internal static class StructureChecks
{
    /// <summary>The lines' components must exist and be active in the company, refer only to each other, and not in a circle.</summary>
    public static async Task<ValidationError?> CheckAsync(IReadRepository<SalaryComponent> components, string company, IReadOnlyList<StructureLine> lines, CancellationToken ct)
    {
        var all = (await components.ListAsync(new ComponentsOfCompanySpec(company), ct)).ToDictionary(c => c.Code);
        var used = new List<SalaryComponent>();
        foreach (var line in lines)
        {
            var code = line.ComponentCode.Trim().ToUpperInvariant();
            if (!all.TryGetValue(code, out var component)) return new ValidationError("lines", $"There is no component {code} in {company}.");
            if (!component.IsActive) return new ValidationError("lines", $"The component {code} is not active.");
            if (line.DefaultAmount is not null && component.Calculation != CalculationKind.Fixed) return new ValidationError("lines", $"{code} is calculated, so it has no default amount.");
            used.Add(component);
        }
        try
        {
            PayCalculator.Order(used);
        }
        catch (DomainException ex)
        {
            return new ValidationError("lines", ex.Message);
        }
        return null;
    }
}

public sealed record ListStructuresQuery(string Company) : IQuery<Result<IReadOnlyList<StructureDto>>>;

public sealed class ListStructuresHandler(IReadRepository<SalaryStructure> structures, CompanyDirectory companies) : IQueryHandler<ListStructuresQuery, Result<IReadOnlyList<StructureDto>>>
{
    public async ValueTask<Result<IReadOnlyList<StructureDto>>> Handle(ListStructuresQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<StructureDto>>();
        return Result<IReadOnlyList<StructureDto>>.Success([.. (await structures.ListAsync(new StructuresOfCompanySpec(company.Value.Code), ct)).Select(StructureDto.Of)]);
    }
}

public sealed record CreateStructureCommand(string Company, string Code, StructureInput Input) : ICommand<Result<StructureDto>>;

public sealed class CreateStructureHandler(IRepository<SalaryStructure> structures, IReadRepository<SalaryComponent> components, CompanyDirectory companies)
    : ICommandHandler<CreateStructureCommand, Result<StructureDto>>
{
    public async ValueTask<Result<StructureDto>> Handle(CreateStructureCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, StructureDto>();
        var structure = SalaryStructure.Create(company.Value.Code, command.Code, command.Input.NameEn, command.Input.NameAr, command.Input.ToLines());
        if (await structures.FirstOrDefaultAsync(new StructureByCodeSpec(structure.CompanyCode, structure.Code), ct) is not null)
            return Result<StructureDto>.Conflict($"The structure {structure.Code} already exists in {structure.CompanyCode}.");
        if (await StructureChecks.CheckAsync(components, structure.CompanyCode, structure.Lines, ct) is { } problem) return Result<StructureDto>.Invalid(problem);
        await structures.AddAsync(structure, ct);
        return StructureDto.Of(structure);
    }
}

public sealed record UpdateStructureCommand(string Company, string Code, int Version, StructureInput Input, bool IsActive) : ICommand<Result<StructureDto>>;

public sealed class UpdateStructureHandler(IRepository<SalaryStructure> structures, IReadRepository<SalaryComponent> components) : ICommandHandler<UpdateStructureCommand, Result<StructureDto>>
{
    public async ValueTask<Result<StructureDto>> Handle(UpdateStructureCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var structure = await structures.FirstOrDefaultAsync(new StructureByCodeSpec(company, command.Code.Trim().ToUpperInvariant()), ct);
        if (structure is null) return Result<StructureDto>.NotFound($"There is no structure {command.Code} in {command.Company}.");
        if (structure.Version != command.Version) return Result<StructureDto>.Conflict(Stale.Message($"The structure {structure.Code}"));

        var candidate = SalaryStructure.Create(company, structure.Code, command.Input.NameEn, command.Input.NameAr, command.Input.ToLines()); // only checks the new lines
        if (await StructureChecks.CheckAsync(components, company, candidate.Lines, ct) is { } problem) return Result<StructureDto>.Invalid(problem);
        structure.Update(command.Input.NameEn, command.Input.NameAr, candidate.Lines, command.IsActive);
        await structures.UpdateAsync(structure, ct);
        return StructureDto.Of(structure);
    }
}
