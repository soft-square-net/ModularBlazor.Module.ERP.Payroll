namespace ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;

/// <summary>
/// One slice of annual taxable income. <paramref name="UpTo"/> is the top of the slice (annual); the last slice has none and runs on without end.
/// The rate is a percentage and applies only to the part of the income inside the slice.
/// </summary>
public sealed record TaxBracket(decimal? UpTo, decimal Rate);

/// <summary>
/// The income tax rule of a company from a date on: the annual personal exemption and the annual brackets. The monthly tax is worked out by annualising the month
/// (see <see cref="StatutoryCalculator"/>). Rows have a start date, are never built into the code, and a row that has started is kept.
/// </summary>
public sealed class TaxRule : AggregateRoot<int>, ITenantOwned
{
    public const int MaxBrackets = 12;

    private readonly List<TaxBracket> _brackets = [];

    private TaxRule() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public DateOnly EffectiveFrom { get; private set; }
    public decimal PersonalExemption { get; private set; }
    public IReadOnlyList<TaxBracket> Brackets => _brackets;
    public int Version { get; private set; }

    public static TaxRule Create(string companyCode, DateOnly effectiveFrom, decimal personalExemption, IReadOnlyList<TaxBracket> brackets)
    {
        var rule = new TaxRule { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), EffectiveFrom = effectiveFrom };
        rule.Set(personalExemption, brackets);
        return rule;
    }

    /// <summary>Changes the numbers of this row. The date stays: a new date is a new row.</summary>
    public void Update(decimal personalExemption, IReadOnlyList<TaxBracket> brackets)
    {
        Set(personalExemption, brackets);
        Version++;
    }

    private void Set(decimal personalExemption, IReadOnlyList<TaxBracket> brackets)
    {
        var exemption = Rules.RuleAmount(personalExemption, "The personal exemption");
        if (brackets.Count is 0 or > MaxBrackets) throw new DomainException($"A tax rule has 1 to {MaxBrackets} brackets.");
        decimal previous = 0;
        for (var i = 0; i < brackets.Count; i++)
        {
            var bracket = brackets[i];
            Rules.Rate(bracket.Rate, "A bracket's rate");
            var last = i == brackets.Count - 1;
            if (last)
            {
                if (bracket.UpTo is not null) throw new DomainException("The last bracket has no upper limit: it covers everything above the one before.");
            }
            else
            {
                if (bracket.UpTo is not { } top) throw new DomainException("Only the last bracket has no upper limit.");
                Rules.RuleAmount(top, "A bracket's upper limit");
                if (top <= previous) throw new DomainException("The brackets' upper limits must rise.");
                previous = top;
            }
        }
        PersonalExemption = exemption;
        _brackets.Clear();
        _brackets.AddRange(brackets);
    }
}

public sealed class TaxRulesOfCompanySpec : Specification<TaxRule>
{
    public TaxRulesOfCompanySpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.EffectiveFrom);
}

public sealed class TaxRuleOnDateSpec : SingleResultSpecification<TaxRule>
{
    public TaxRuleOnDateSpec(string company, DateOnly effectiveFrom) => Query.Where(r => r.CompanyCode == company && r.EffectiveFrom == effectiveFrom);
}
