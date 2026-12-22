namespace ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;

/// <summary>
/// The social insurance rule of a company from a date on: the shares of the insurable wage that the employee and the employer pay, and the lowest and highest
/// insurable wage. Egypt changes these every year, so they are rows with a start date and are never built into the code. The row in force on a day is the one
/// with the latest start date not after it; a row that has started is kept, because months were calculated from it.
/// </summary>
public sealed class InsuranceRule : AggregateRoot<int>, ITenantOwned
{
    private InsuranceRule() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public DateOnly EffectiveFrom { get; private set; }
    public decimal MinWage { get; private set; }
    public decimal MaxWage { get; private set; }
    public decimal EmployeeRate { get; private set; }
    public decimal EmployerRate { get; private set; }
    public int Version { get; private set; }

    public static InsuranceRule Create(string companyCode, DateOnly effectiveFrom, decimal minWage, decimal maxWage, decimal employeeRate, decimal employerRate)
    {
        var rule = new InsuranceRule { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), EffectiveFrom = effectiveFrom };
        rule.Set(minWage, maxWage, employeeRate, employerRate);
        return rule;
    }

    /// <summary>Changes the numbers of this row. The date stays: a new date is a new row.</summary>
    public void Update(decimal minWage, decimal maxWage, decimal employeeRate, decimal employerRate)
    {
        Set(minWage, maxWage, employeeRate, employerRate);
        Version++;
    }

    private void Set(decimal minWage, decimal maxWage, decimal employeeRate, decimal employerRate)
    {
        var min = Rules.RuleAmount(minWage, "The lowest insurable wage");
        var max = Rules.RuleAmount(maxWage, "The highest insurable wage");
        if (max <= 0 || max < min) throw new DomainException("The highest insurable wage must be more than zero and not less than the lowest.");
        MinWage = min;
        MaxWage = max;
        EmployeeRate = Rules.Rate(employeeRate, "The employee's share");
        EmployerRate = Rules.Rate(employerRate, "The employer's share");
    }
}

public sealed class InsuranceRulesOfCompanySpec : Specification<InsuranceRule>
{
    public InsuranceRulesOfCompanySpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.EffectiveFrom);
}

public sealed class InsuranceRuleOnDateSpec : SingleResultSpecification<InsuranceRule>
{
    public InsuranceRuleOnDateSpec(string company, DateOnly effectiveFrom) => Query.Where(r => r.CompanyCode == company && r.EffectiveFrom == effectiveFrom);
}
