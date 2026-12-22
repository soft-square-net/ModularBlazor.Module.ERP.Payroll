using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;

public enum RunStatus
{
    /// <summary>Opened, nothing calculated.</summary>
    Draft,

    /// <summary>Payslips worked out; can be worked out again.</summary>
    Calculated,

    /// <summary>Checked and approved: locked.</summary>
    Approved,

    /// <summary>Posted to Finance (a later slice): locked.</summary>
    Posted
}

/// <summary>
/// A company's payroll for one month. It goes Draft, Calculated (as often as needed), Approved. Approving locks it: nothing is recalculated afterwards, so what was
/// approved is what is paid and posted. A run keeps the settings it was calculated with.
/// </summary>
public sealed class PayrollRun : AggregateRoot<int>, ITenantOwned
{
    private readonly List<Payslip> _payslips = [];

    private PayrollRun() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public RunStatus Status { get; private set; }
    public string Currency { get; private set; } = "";

    public int DaysInMonth { get; private set; }
    public decimal HoursPerDay { get; private set; }
    public decimal OvertimeMultiplier { get; private set; }
    public bool DeductAbsence { get; private set; }
    public bool RequireAttendance { get; private set; }
    public bool RequireSecondApprover { get; private set; }

    public DateTimeOffset? CalculatedAt { get; private set; }
    public string? CalculatedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public string? ApprovedBy { get; private set; }
    public IReadOnlyList<Payslip> Payslips => _payslips;
    public int Version { get; private set; }

    public bool HasWarnings => _payslips.Any(p => p.Warning is not null);

    public decimal Gross => _payslips.Sum(p => p.Gross);
    public decimal Deductions => _payslips.Sum(p => p.Deductions);
    public decimal EmployeeInsurance => _payslips.Sum(p => p.EmployeeInsurance);
    public decimal EmployerInsurance => _payslips.Sum(p => p.EmployerInsurance);
    public decimal IncomeTax => _payslips.Sum(p => p.IncomeTax);
    public decimal NetPay => _payslips.Sum(p => p.NetPay);

    public static PayrollRun Open(string companyCode, int year, int month, string currency)
    {
        if (year is < 2000 or > 2100) throw new DomainException("The year is between 2000 and 2100.");
        if (month is < 1 or > 12) throw new DomainException("The month is 1 to 12.");
        var values = SettingsValues.Defaults;
        var run = new PayrollRun { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Year = year, Month = month, Currency = currency };
        run.Take(values);
        return run;
    }

    /// <summary>Replaces the payslips with newly worked out ones, taking the settings they were worked out with. Not after approval.</summary>
    public void Calculate(SettingsValues settings, IReadOnlyList<Payslip> payslips, string? user, DateTimeOffset at)
    {
        if (Status is RunStatus.Approved or RunStatus.Posted) throw new DomainException("An approved run is locked and cannot be calculated again.");
        Take(settings);
        _payslips.Clear();
        _payslips.AddRange(payslips);
        Status = RunStatus.Calculated;
        CalculatedAt = at;
        CalculatedBy = Rules.Text(user, 100, "user");
        Version++;
    }

    /// <summary>Approves a calculated run that has no warnings. Nothing changes afterwards.</summary>
    public void Approve(string? user, DateTimeOffset at)
    {
        if (Status != RunStatus.Calculated) throw new DomainException(Status == RunStatus.Draft ? "Calculate the run first." : "The run is already approved.");
        if (_payslips.Count == 0) throw new DomainException("There is nothing to approve: no employee was paid this month.");
        if (HasWarnings) throw new DomainException("Some payslips have warnings. Put them right and calculate again.");
        if (RequireSecondApprover && user is not null && user == CalculatedBy) throw new DomainException("The person who calculated the run cannot approve it.");
        Status = RunStatus.Approved;
        ApprovedAt = at;
        ApprovedBy = Rules.Text(user, 100, "user");
        Version++;
    }

    /// <summary>A run is discarded only before approval.</summary>
    public void EnsureCanBeDeleted()
    {
        if (Status is RunStatus.Approved or RunStatus.Posted) throw new DomainException("An approved run is kept.");
    }

    private void Take(SettingsValues v) =>
        (DaysInMonth, HoursPerDay, OvertimeMultiplier, DeductAbsence, RequireAttendance, RequireSecondApprover) =
            (v.DaysInMonth, v.HoursPerDay, v.OvertimeMultiplier, v.DeductAbsence, v.RequireAttendance, v.RequireSecondApprover);

    public SettingsValues Settings => new(DaysInMonth, HoursPerDay, OvertimeMultiplier, DeductAbsence, RequireAttendance, RequireSecondApprover);
}

public sealed class RunsOfCompanySpec : Specification<PayrollRun>
{
    public RunsOfCompanySpec(string company) => Query.Where(r => r.CompanyCode == company).OrderByDescending(r => r.Year).ThenByDescending(r => r.Month);
}

public sealed class RunOfMonthSpec : SingleResultSpecification<PayrollRun>
{
    public RunOfMonthSpec(string company, int year, int month, bool withPayslips = true)
    {
        Query.Where(r => r.CompanyCode == company && r.Year == year && r.Month == month);
        if (withPayslips) Query.Include(r => r.Payslips);
    }
}
