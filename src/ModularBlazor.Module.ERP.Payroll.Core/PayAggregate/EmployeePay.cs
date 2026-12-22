using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

namespace ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;

/// <summary>The amount of one fixed component for one employee.</summary>
public sealed record PayAmount(string ComponentCode, decimal Amount);

/// <summary>
/// What an employee is paid from a date on: the salary structure that applies and the amounts of its fixed components. A raise is a new row with a later date;
/// the row with the latest date not after a day is the one in force that day. Rows are never overwritten by a raise, so past months can be recalculated.
/// </summary>
public sealed class EmployeePay : AggregateRoot<int>, ITenantOwned
{
    public const int MaxAmounts = SalaryStructure.MaxLines;

    private readonly List<PayAmount> _amounts = [];

    private EmployeePay() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public DateOnly EffectiveFrom { get; private set; }
    public string StructureCode { get; private set; } = "";
    public IReadOnlyList<PayAmount> Amounts => _amounts;
    /// <summary>Whether social insurance is taken (an employee outside the scheme is not insured). From this row's date on.</summary>
    public bool IsInsured { get; private set; } = true;
    public int Version { get; private set; }

    /// <summary>The amount set for a component of this row, if any.</summary>
    public decimal? AmountOf(string componentCode) => _amounts.FirstOrDefault(a => a.ComponentCode == componentCode)?.Amount;

    public static EmployeePay Create(string companyCode, string employeeNumber, DateOnly effectiveFrom, string structureCode, IReadOnlyList<PayAmount> amounts, bool isInsured = true)
    {
        var pay = new EmployeePay
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            EmployeeNumber = Rules.Code(employeeNumber, 20),
            EffectiveFrom = effectiveFrom,
            IsInsured = isInsured
        };
        pay.Set(structureCode, amounts);
        return pay;
    }

    /// <summary>Changes the structure and amounts of this row. The date stays: a new date is a new row.</summary>
    public void Update(string structureCode, IReadOnlyList<PayAmount> amounts, bool isInsured = true)
    {
        Set(structureCode, amounts);
        IsInsured = isInsured;
        Version++;
    }

    private void Set(string structureCode, IReadOnlyList<PayAmount> amounts)
    {
        var normal = amounts.Select(a => new PayAmount(Rules.Identifier(a.ComponentCode, SalaryComponent.CodeMaxLength), a.Amount)).ToList();
        if (normal.Count > MaxAmounts) throw new DomainException($"At most {MaxAmounts} amounts.");
        if (normal.Select(a => a.ComponentCode).Distinct().Count() != normal.Count) throw new DomainException("A component has two amounts.");
        if (normal.Any(a => a.Amount < 0 || a.Amount > Rules.MaxAmount || a.Amount != Rules.Pay(a.Amount))) throw new DomainException("An amount is not negative and has at most two decimals.");
        StructureCode = Rules.Identifier(structureCode, SalaryStructure.CodeMaxLength);
        _amounts.Clear();
        _amounts.AddRange(normal);
    }
}

public sealed class PayOfEmployeeSpec : Specification<EmployeePay>
{
    public PayOfEmployeeSpec(string company, string employee) =>
        Query.Where(p => p.CompanyCode == company && p.EmployeeNumber == employee).OrderByDescending(p => p.EffectiveFrom);
}

public sealed class PayOfCompanySpec : Specification<EmployeePay>
{
    public PayOfCompanySpec(string company) => Query.Where(p => p.CompanyCode == company).AsNoTracking();
}

public sealed class PayOnDateSpec : SingleResultSpecification<EmployeePay>
{
    public PayOnDateSpec(string company, string employee, DateOnly effectiveFrom) =>
        Query.Where(p => p.CompanyCode == company && p.EmployeeNumber == employee && p.EffectiveFrom == effectiveFrom);
}
