namespace ModularBlazor.Module.ERP.Payroll.UseCases;

/// <summary>
/// The events this module reads, and the one it publishes: the posting request, with totals only (never a person's pay).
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

    /// <summary>What payroll asks Finance to book: totals of an approved run, never a person's pay.</summary>
    public const string PostingRequested = "erp-payroll.posting-requested.v1";

    /// <summary>A run Finance booked: totals per department for reports, never a person's pay.</summary>
    public const string RunPosted = "erp-payroll.run-posted.v1";

    /// <summary>Finance's answers to this module's posting requests; the module's id is on the document of each.</summary>
    public const string EntryPosted = "erp-finance.entry-posted.v1";
    public const string PostingRejected = "erp-finance.posting-rejected.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, EmployeeChanged, ContractChanged, AttendanceClosed, EntryPosted, PostingRejected];
}
