namespace ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;

/// <summary>
/// This module's copy of an employee, kept from <c>erp-hr.employee-changed.v1</c>: only what payroll needs. A change that arrives out of order (an older
/// version) is ignored.
/// </summary>
public sealed class EmployeeCopy : AggregateRoot<int>, ITenantOwned
{
    private EmployeeCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>"active", "on-leave" or "left", as HR says it.</summary>
    public string Status { get; private set; } = "";

    public DateOnly HireDate { get; private set; }
    public DateOnly? LeftOn { get; private set; }

    /// <summary>The version of HR's employee this copy was made from.</summary>
    public int SourceVersion { get; private set; }

    /// <summary>The employee's department (an Organization unit) as HR says it; null when none is set. Used to total a run per department, never to show pay.</summary>
    public Guid? DepartmentUnitId { get; private set; }

    public string? DepartmentPath { get; private set; }

    public static EmployeeCopy Create(string companyCode, string number, string nameEn, string nameAr, string status, DateOnly hireDate, DateOnly? leftOn, int version, Guid? departmentUnitId = null, string? departmentPath = null)
    {
        var copy = new EmployeeCopy { CompanyCode = companyCode.Trim().ToUpperInvariant(), Number = number.Trim().ToUpperInvariant(), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, status, hireDate, leftOn, version, departmentUnitId, departmentPath);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, string status, DateOnly hireDate, DateOnly? leftOn, int version, Guid? departmentUnitId = null, string? departmentPath = null)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, Status, HireDate, LeftOn, SourceVersion) = (nameEn, nameAr, status, hireDate, leftOn, version);
        (DepartmentUnitId, DepartmentPath) = (departmentUnitId, departmentPath);
        return true;
    }
}

public sealed class EmployeeCopyByNumberSpec : SingleResultSpecification<EmployeeCopy>
{
    public EmployeeCopyByNumberSpec(string company, string number) => Query.Where(e => e.CompanyCode == company && e.Number == number);
}

public sealed class AllEmployeeCopiesSpec : Specification<EmployeeCopy>
{
    public AllEmployeeCopiesSpec(string company) => Query.Where(e => e.CompanyCode == company).OrderBy(e => e.Number).AsNoTracking();
}

public sealed class EmployeeCopiesSpec : Specification<EmployeeCopy>
{
    public EmployeeCopiesSpec(string company, string? search, int take)
    {
        Query.Where(e => e.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(e => e.Number.ToLower().Contains(text) || e.NameEn.ToLower().Contains(text) || e.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(e => e.Number).Take(take).AsNoTracking();
    }
}
