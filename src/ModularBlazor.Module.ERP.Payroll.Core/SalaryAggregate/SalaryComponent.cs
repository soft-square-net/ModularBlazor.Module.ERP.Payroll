namespace ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

public enum ComponentKind
{
    Earning = 0,
    Deduction = 1
}

public enum CalculationKind
{
    /// <summary>An amount that is set for each employee (or by the structure).</summary>
    Fixed = 0,

    /// <summary>A percent of another component.</summary>
    Percent = 1,

    /// <summary>An arithmetic <see cref="Salary.Formula"/> over other components.</summary>
    Formula = 2
}

/// <summary>What is typed on the component form.</summary>
public sealed record ComponentDetails(
    string? NameEn, string? NameAr, ComponentKind Kind, CalculationKind Calculation, string? BaseComponent, decimal Percent, string? Formula, bool IsTaxable, bool IsInsurable);

/// <summary>
/// A part of pay: an earning (basic salary, housing, transport) or a deduction (a loan instalment, a fine). Its amount is fixed, a percent of another component, or a
/// formula over others. Earnings can be marked taxable and insurable: those flags decide what the income tax and the social insurance of the Egypt rules (P2) are
/// calculated on. The statutory insurance and tax themselves are not components: the rules calculate them.
/// </summary>
public sealed class SalaryComponent : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 20;
    public const decimal MaxPercent = 1000m;

    private SalaryComponent() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public ComponentKind Kind { get; private set; }
    public CalculationKind Calculation { get; private set; }

    /// <summary>For a percent: the component it is a percent of.</summary>
    public string? BaseComponent { get; private set; }

    public decimal Percent { get; private set; }
    public string? FormulaText { get; private set; }
    public bool IsTaxable { get; private set; }
    public bool IsInsurable { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    /// <summary>The codes of the components this one's amount is worked out from.</summary>
    public IReadOnlyCollection<string> References => Calculation switch
    {
        CalculationKind.Percent => [BaseComponent!],
        CalculationKind.Formula => [.. Formula.Parse(FormulaText).Variables],
        _ => []
    };

    public static SalaryComponent Create(string companyCode, string code, ComponentDetails details)
    {
        var component = new SalaryComponent
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Code = Rules.Identifier(code, CodeMaxLength),
            IsActive = true
        };
        component.Set(details);
        return component;
    }

    public void Update(ComponentDetails details, bool isActive)
    {
        Set(details);
        IsActive = isActive;
        Version++;
    }

    private void Set(ComponentDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        if (d.Kind == ComponentKind.Deduction && (d.IsTaxable || d.IsInsurable)) throw new DomainException("Only an earning can be taxable or insurable.");
        string? baseComponent = null;
        string? formula = null;
        var percent = 0m;
        switch (d.Calculation)
        {
            case CalculationKind.Fixed:
                if (!string.IsNullOrWhiteSpace(d.BaseComponent) || !string.IsNullOrWhiteSpace(d.Formula) || d.Percent != 0)
                    throw new DomainException("A fixed component has no percent and no formula.");
                break;
            case CalculationKind.Percent:
                baseComponent = Rules.Identifier(d.BaseComponent, CodeMaxLength);
                if (baseComponent == Code) throw new DomainException("A component cannot be a percent of itself.");
                if (d.Percent <= 0 || d.Percent > MaxPercent) throw new DomainException($"A percent is more than 0 and at most {MaxPercent:0}.");
                if (d.Percent != decimal.Round(d.Percent, 2)) throw new DomainException("A percent has at most two decimals.");
                if (!string.IsNullOrWhiteSpace(d.Formula)) throw new DomainException("A percent component has no formula.");
                percent = d.Percent;
                break;
            default:
                var parsed = Formula.Parse(d.Formula);
                if (parsed.Variables.Contains(Code)) throw new DomainException("A formula cannot use its own component.");
                foreach (var name in parsed.Variables) Rules.Identifier(name, CodeMaxLength);
                if (!string.IsNullOrWhiteSpace(d.BaseComponent) || d.Percent != 0) throw new DomainException("A formula component has no percent.");
                formula = parsed.Text;
                break;
        }
        (NameEn, NameAr, Kind, Calculation, BaseComponent, Percent, FormulaText, IsTaxable, IsInsurable) =
            (en, ar, d.Kind, d.Calculation, baseComponent, percent, formula, d.IsTaxable, d.IsInsurable);
    }
}

public sealed class ComponentsOfCompanySpec : Specification<SalaryComponent>
{
    public ComponentsOfCompanySpec(string company) => Query.Where(c => c.CompanyCode == company).OrderBy(c => c.Code);
}

public sealed class ComponentByCodeSpec : SingleResultSpecification<SalaryComponent>
{
    public ComponentByCodeSpec(string company, string code) => Query.Where(c => c.CompanyCode == company && c.Code == code);
}
