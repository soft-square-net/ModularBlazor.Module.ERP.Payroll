namespace ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;

/// <summary>
/// How a company's payroll turns attendance into money. One row per company; a run keeps a copy of what was in force when it was calculated.
/// </summary>
public sealed class PayrollSettings : AggregateRoot<int>, ITenantOwned
{
    public const int DefaultDaysInMonth = 30;
    public const decimal DefaultHoursPerDay = 8;
    public const decimal DefaultOvertimeMultiplier = 1.35m;

    private PayrollSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>The days a month counts as when pay is cut by days (30 by custom). An unpaid day takes 1/this of the month's pay.</summary>
    public int DaysInMonth { get; private set; } = DefaultDaysInMonth;

    /// <summary>Working hours of a day, for the hourly rate of overtime.</summary>
    public decimal HoursPerDay { get; private set; } = DefaultHoursPerDay;

    /// <summary>What an overtime hour is paid as a multiple of the hourly rate; 0 means overtime is not paid by payroll.</summary>
    public decimal OvertimeMultiplier { get; private set; } = DefaultOvertimeMultiplier;

    /// <summary>Whether days of absence (not unpaid leave, which is always cut) are taken off pay.</summary>
    public bool DeductAbsence { get; private set; } = true;

    /// <summary>Whether an employee without closed attendance totals for the month blocks the run's approval.</summary>
    public bool RequireAttendance { get; private set; } = true;

    /// <summary>Whether the person who calculated a run may not be the one who approves it.</summary>
    public bool RequireSecondApprover { get; private set; } = true;

    public int Version { get; private set; }

    public static PayrollSettings Create(string companyCode, SettingsValues values)
    {
        var settings = new PayrollSettings { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength) };
        settings.Set(values);
        return settings;
    }

    public void Update(SettingsValues values)
    {
        Set(values);
        Version++;
    }

    public SettingsValues Values => new(DaysInMonth, HoursPerDay, OvertimeMultiplier, DeductAbsence, RequireAttendance, RequireSecondApprover);

    private void Set(SettingsValues v)
    {
        if (v.DaysInMonth is < 28 or > 31) throw new DomainException("A month counts as 28 to 31 days.");
        if (v.HoursPerDay is <= 0 or > 24 || v.HoursPerDay != Rules.Pay(v.HoursPerDay)) throw new DomainException("A working day has more than 0 and at most 24 hours (two decimals).");
        if (v.OvertimeMultiplier is < 0 or > 5 || v.OvertimeMultiplier != Rules.Pay(v.OvertimeMultiplier)) throw new DomainException("The overtime multiple is from 0 (not paid) to 5, with at most two decimals.");
        (DaysInMonth, HoursPerDay, OvertimeMultiplier, DeductAbsence, RequireAttendance, RequireSecondApprover) =
            (v.DaysInMonth, v.HoursPerDay, v.OvertimeMultiplier, v.DeductAbsence, v.RequireAttendance, v.RequireSecondApprover);
    }
}

/// <summary>The settings' numbers, as a value (the stored row's, the defaults, or the copy a run keeps).</summary>
public sealed record SettingsValues(int DaysInMonth, decimal HoursPerDay, decimal OvertimeMultiplier, bool DeductAbsence, bool RequireAttendance, bool RequireSecondApprover)
{
    public static SettingsValues Defaults { get; } = new(PayrollSettings.DefaultDaysInMonth, PayrollSettings.DefaultHoursPerDay, PayrollSettings.DefaultOvertimeMultiplier, true, true, true);
}

public sealed class PayrollSettingsOfCompanySpec : SingleResultSpecification<PayrollSettings>
{
    public PayrollSettingsOfCompanySpec(string company) => Query.Where(s => s.CompanyCode == company);
}
