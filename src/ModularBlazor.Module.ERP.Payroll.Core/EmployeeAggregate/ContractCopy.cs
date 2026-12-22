namespace ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;

/// <summary>This module's copy of an employee's contract (no pay: HR never holds it), kept from <c>erp-hr.contract-changed.v1</c>. Payroll runs use the contract in force.</summary>
public sealed class ContractCopy : AggregateRoot<int>, ITenantOwned
{
    private ContractCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public int Sequence { get; private set; }
    public string Type { get; private set; } = "";
    public DateOnly StartDate { get; private set; }

    /// <summary>The last day: the end date, or the day it was terminated when that came first; null while open.</summary>
    public DateOnly? EffectiveEnd { get; private set; }

    public string JobTitleEn { get; private set; } = "";
    public string JobTitleAr { get; private set; } = "";
    public int WorkingDaysPerWeek { get; private set; }
    public bool IsTerminated { get; private set; }
    public int SourceVersion { get; private set; }

    public static ContractCopy Create(string companyCode, string employeeNumber, int sequence, string type, DateOnly start, DateOnly? effectiveEnd,
        string jobTitleEn, string jobTitleAr, int workingDays, bool terminated, int version)
    {
        var copy = new ContractCopy
        {
            CompanyCode = companyCode.Trim().ToUpperInvariant(), EmployeeNumber = employeeNumber.Trim().ToUpperInvariant(), Sequence = sequence, SourceVersion = -1
        };
        copy.Apply(type, start, effectiveEnd, jobTitleEn, jobTitleAr, workingDays, terminated, version);
        return copy;
    }

    public bool Apply(string type, DateOnly start, DateOnly? effectiveEnd, string jobTitleEn, string jobTitleAr, int workingDays, bool terminated, int version)
    {
        if (version <= SourceVersion) return false;
        (Type, StartDate, EffectiveEnd, JobTitleEn, JobTitleAr, WorkingDaysPerWeek, IsTerminated, SourceVersion) =
            (type, start, effectiveEnd, jobTitleEn, jobTitleAr, workingDays, terminated, version);
        return true;
    }

    /// <summary>The contract covers the day.</summary>
    public bool Covers(DateOnly day) => StartDate <= day && (EffectiveEnd is null || day <= EffectiveEnd);
}

public sealed class ContractCopyBySequenceSpec : SingleResultSpecification<ContractCopy>
{
    public ContractCopyBySequenceSpec(string company, string employee, int sequence) =>
        Query.Where(c => c.CompanyCode == company && c.EmployeeNumber == employee && c.Sequence == sequence);
}

public sealed class ContractCopiesOfEmployeeSpec : Specification<ContractCopy>
{
    public ContractCopiesOfEmployeeSpec(string company, string employee) =>
        Query.Where(c => c.CompanyCode == company && c.EmployeeNumber == employee).OrderByDescending(c => c.StartDate).AsNoTracking();
}
