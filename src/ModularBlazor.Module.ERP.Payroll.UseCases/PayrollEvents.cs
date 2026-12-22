namespace ModularBlazor.Module.ERP.Payroll.UseCases;

/// <summary>
/// The events this module reads. Payroll publishes none yet: its events will carry totals per cost centre, never a person's pay.
/// </summary>
public static class PayrollEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>HR's employees (no pay, no national id), to keep this module's copies.</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>HR's contracts (no pay), to keep this module's copies.</summary>
    public const string ContractChanged = "erp-hr.contract-changed.v1";

    /// <summary>HR's closed attendance totals of a month, per employee.</summary>
    public const string AttendanceClosed = "erp-hr.attendance-closed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, EmployeeChanged, ContractChanged, AttendanceClosed];
}
