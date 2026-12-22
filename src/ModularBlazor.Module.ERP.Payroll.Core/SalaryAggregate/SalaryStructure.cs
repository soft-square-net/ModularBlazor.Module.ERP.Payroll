namespace ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

/// <summary>One component in a structure. A fixed component can carry a default amount, which an employee's pay may replace.</summary>
public sealed record StructureLine(string ComponentCode, decimal? DefaultAmount);

/// <summary>
/// A named set of components that an employee's pay follows ("Journalists", "Managers"). It only lists components: that the components exist, that each one
/// it refers to is in the same structure and that nothing refers back to itself is checked with the company's components by <see cref="PayCalculator"/>.
/// </summary>
public sealed class SalaryStructure : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 20;
    public const int MaxLines = 40;

    private readonly List<StructureLine> _lines = [];

    private SalaryStructure() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public IReadOnlyList<StructureLine> Lines => _lines;
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static SalaryStructure Create(string companyCode, string code, string? nameEn, string? nameAr, IReadOnlyList<StructureLine> lines)
    {
        var structure = new SalaryStructure
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Code = Rules.Identifier(code, CodeMaxLength),
            IsActive = true
        };
        structure.Set(nameEn, nameAr, lines);
        return structure;
    }

    public void Update(string? nameEn, string? nameAr, IReadOnlyList<StructureLine> lines, bool isActive)
    {
        Set(nameEn, nameAr, lines);
        IsActive = isActive;
        Version++;
    }

    private void Set(string? nameEn, string? nameAr, IReadOnlyList<StructureLine> lines)
    {
        var (en, ar) = Rules.Names(nameEn, nameAr);
        if (lines.Count == 0) throw new DomainException("A structure needs at least one component.");
        if (lines.Count > MaxLines) throw new DomainException($"A structure has at most {MaxLines} components.");
        var normal = lines.Select(l => new StructureLine(Rules.Identifier(l.ComponentCode, SalaryComponent.CodeMaxLength), l.DefaultAmount)).ToList();
        if (normal.Select(l => l.ComponentCode).Distinct().Count() != normal.Count) throw new DomainException("A component is in the structure twice.");
        if (normal.Any(l => l.DefaultAmount is { } a && (a < 0 || a > Rules.MaxAmount || a != Rules.Pay(a))))
            throw new DomainException("A default amount is not negative and has at most two decimals.");
        (NameEn, NameAr) = (en, ar);
        _lines.Clear();
        _lines.AddRange(normal);
    }
}

public sealed class StructuresOfCompanySpec : Specification<SalaryStructure>
{
    public StructuresOfCompanySpec(string company) => Query.Where(s => s.CompanyCode == company).OrderBy(s => s.Code);
}

public sealed class StructureByCodeSpec : SingleResultSpecification<SalaryStructure>
{
    public StructureByCodeSpec(string company, string code) => Query.Where(s => s.CompanyCode == company && s.Code == code);
}
