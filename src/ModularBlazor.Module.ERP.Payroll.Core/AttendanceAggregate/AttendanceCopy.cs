namespace ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;

/// <summary>
/// One employee's closed attendance totals for a month, kept from <c>erp-hr.attendance-closed.v1</c>. A month closed again carries a higher revision and replaces the totals;
/// an older revision is ignored.
/// </summary>
public sealed class AttendanceCopy : AggregateRoot<int>, ITenantOwned
{
    private AttendanceCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public decimal DaysWorked { get; private set; }
    public decimal AbsenceDays { get; private set; }
    public int LateMinutes { get; private set; }
    public decimal OvertimeHours { get; private set; }
    public decimal UnpaidLeaveDays { get; private set; }
    public int Revision { get; private set; }

    public static AttendanceCopy Create(
        string company, string employee, int year, int month, decimal daysWorked, decimal absenceDays, int lateMinutes, decimal overtimeHours, decimal unpaidLeaveDays, int revision)
    {
        var copy = new AttendanceCopy
        {
            CompanyCode = company.Trim().ToUpperInvariant(), EmployeeNumber = employee.Trim().ToUpperInvariant(), Year = year, Month = month, Revision = -1
        };
        copy.Apply(daysWorked, absenceDays, lateMinutes, overtimeHours, unpaidLeaveDays, revision);
        return copy;
    }

    /// <returns>False when the revision is not newer than the copy's.</returns>
    public bool Apply(decimal daysWorked, decimal absenceDays, int lateMinutes, decimal overtimeHours, decimal unpaidLeaveDays, int revision)
    {
        if (revision <= Revision) return false;
        (DaysWorked, AbsenceDays, LateMinutes, OvertimeHours, UnpaidLeaveDays, Revision) = (daysWorked, absenceDays, lateMinutes, overtimeHours, unpaidLeaveDays, revision);
        return true;
    }
}

public sealed class AttendanceCopyOfMonthSpec : Specification<AttendanceCopy>
{
    public AttendanceCopyOfMonthSpec(string company, int year, int month) => Query.Where(a => a.CompanyCode == company && a.Year == year && a.Month == month);
}

public sealed class AttendanceCopyOfEmployeeSpec : SingleResultSpecification<AttendanceCopy>
{
    public AttendanceCopyOfEmployeeSpec(string company, string employee, int year, int month) =>
        Query.Where(a => a.CompanyCode == company && a.EmployeeNumber == employee && a.Year == year && a.Month == month);
}
