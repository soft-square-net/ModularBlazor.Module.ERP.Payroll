using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

// The messages as Finance reads and writes them (its own copy of them). A shape never changes.

/// <summary>One department's totals in a posted run. <c>UnitId</c> is null for employees without a department.</summary>
public sealed record DepartmentTotals(
    Guid? UnitId, string? Path, int Headcount, decimal Gross, decimal EmployerInsurance, decimal EmployeeInsurance, decimal IncomeTax, decimal Deductions, decimal NetPay);

/// <summary><c>erp-payroll.run-posted.v1</c>: a run booked in Finance, totalled per department. <c>Version</c> is the send number, so a later send replaces an earlier one.</summary>
public sealed record RunPosted(string CompanyCode, int Year, int Month, string Currency, string EntryNumber, int Version, IReadOnlyList<DepartmentTotals> Departments);

public sealed record DocumentRef(string SourceModule, string DocumentType, string DocumentId, int Version);

/// <param name="Amount">In the request's currency; positive is the side of the company's posting rule, negative takes back.</param>
public sealed record PostingLine(string Role, decimal Amount, string? CostCentre = null);

/// <summary><c>erp-payroll.posting-requested.v1</c>.</summary>
public sealed record PostingRequested(
    DocumentRef Document, string CompanyCode, DateOnly Date, string Currency, decimal ExchangeRate, IReadOnlyList<PostingLine> Lines, string? Description = null);

/// <summary><c>erp-finance.entry-posted.v1</c>.</summary>
public sealed record EntryPosted(DocumentRef Document, string CompanyCode, string EntryNumber, DateOnly Date);

/// <summary><c>erp-finance.posting-rejected.v1</c>.</summary>
public sealed record PostingRejected(DocumentRef Document, string CompanyCode, string Code, string Reason);

/// <summary>
/// What an approved run asks of Finance: the company's totals as amounts by role, never accounts and never a person's pay. The company's posting rules for the document type
/// <c>payroll-run</c> say which account each role is. Every role is a positive amount of its own side:
/// <list type="bullet">
/// <item><c>salary-expense</c> (debit): gross pay plus the employer's insurance share.</item>
/// <item><c>net-pay-due</c> (credit): what is owed to employees.</item>
/// <item><c>income-tax-due</c> (credit): tax withheld, owed to the tax authority.</item>
/// <item><c>social-insurance-due</c> (credit): employee and employer shares, owed to the insurance authority.</item>
/// <item><c>deductions-due</c> (credit): the structures' deductions (loan recoveries and the like); only when there are any.</item>
/// </list>
/// They balance by the payslips' own arithmetic (net = gross - deductions - employee insurance - tax). There is no cost centre yet: HR does not tell payroll an employee's department.
/// </summary>
public static class LedgerRequests
{
    public const string SourceModule = "erp-payroll";
    public const string DocumentType = "payroll-run";

    public static string IdOf(PayrollRun run) => $"{run.CompanyCode}-{run.Year}-{run.Month:00}";

    public static DateOnly DateOf(PayrollRun run) => new DateOnly(run.Year, run.Month, 1).AddMonths(1).AddDays(-1);

    /// <summary>The lines of the run; empty when there is nothing to book. Throws when the totals do not balance (which the arithmetic of a payslip prevents).</summary>
    public static IReadOnlyList<PostingLine> Lines(PayrollRun run)
    {
        var debit = run.Gross + run.EmployerInsurance;
        var credits = new[]
        {
            new PostingLine("net-pay-due", run.NetPay), new PostingLine("income-tax-due", run.IncomeTax),
            new PostingLine("social-insurance-due", run.EmployeeInsurance + run.EmployerInsurance), new PostingLine("deductions-due", run.Deductions)
        }.Where(l => l.Amount != 0).ToList();
        if (debit != credits.Sum(l => l.Amount)) throw new DomainException("The run's totals do not balance: gross pay and the employer's insurance must equal net pay, tax, insurance and deductions.");
        return debit == 0 ? [] : [new PostingLine("salary-expense", debit), .. credits];
    }

    /// <summary>The booked run's totals per department (employees without one together), never a person's pay.</summary>
    public static RunPosted Posted(PayrollRun run) => new(run.CompanyCode, run.Year, run.Month, run.Currency, run.LedgerEntry ?? "", run.LedgerAttempt,
        [.. run.Payslips.GroupBy(p => p.DepartmentUnitId).Select(g => new DepartmentTotals(g.Key, g.First().DepartmentPath, g.Count(), g.Sum(p => p.Gross), g.Sum(p => p.EmployerInsurance),
            g.Sum(p => p.EmployeeInsurance), g.Sum(p => p.IncomeTax), g.Sum(p => p.Deductions), g.Sum(p => p.NetPay))).OrderBy(d => d.Path)]);

    /// <summary>Publishes the booked run's totals: when Finance answers, and again for a replay (the same event, built from the same run).</summary>
    public static void PublishPosted(IIntegrationEvents events, PayrollRun run) =>
        events.Publish(PayrollEvents.RunPosted, Posted(run), $"payroll-run-posted:{IdOf(run)}");

    public static void Send(IIntegrationEvents events, PayrollRun run, IReadOnlyList<PostingLine> lines, int attempt) =>
        events.Publish(PayrollEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, DocumentType, IdOf(run), attempt), run.CompanyCode, DateOf(run), run.Currency, 1m, lines, $"Payroll {run.CompanyCode} {run.Year}-{run.Month:00}"),
            $"{DocumentType}:{IdOf(run)}");
}

public sealed record PostRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>
/// Asks Finance to book an approved run (or a refused one again, once the accountant fixed the rule or reopened the period). The request is saved with the run in one transaction.
/// The answer arrives as an event and makes the run Posted.
/// </summary>
public sealed class PostRunHandler(IRepository<PayrollRun> runs, IIntegrationEvents events) : ICommandHandler<PostRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(PostRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(command.Company.Trim().ToUpperInvariant(), command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no payroll run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status == RunStatus.Posted) return Result<RunDto>.Conflict("The run is already posted to Finance.");
        if (run.Status != RunStatus.Approved) return Result<RunDto>.Conflict("Approve the run before sending it to Finance.");
        if (run.LedgerStatus == LedgerStatus.Pending) return Result<RunDto>.Conflict("The run was sent to Finance and is waiting for its answer.");

        var lines = LedgerRequests.Lines(run);
        if (lines.Count == 0) return Result<RunDto>.Conflict("There is nothing to book: the run's totals are zero.");
        var attempt = run.SendToLedger();
        LedgerRequests.Send(events, run, lines, attempt);
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

/// <summary>Takes <c>erp-finance.entry-posted.v1</c>: the entry for a run of this module is written. The platform saves with the inbox row.</summary>
public sealed class EntryPostedHandler(IRepository<PayrollRun> runs, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<EntryPosted>();
        if (await LedgerAnswers.FindAsync(runs, answer.Document, answer.CompanyCode, ct, true) is { } run && run.LedgerBooked(answer.Document.Version, answer.EntryNumber))
            LedgerRequests.PublishPosted(events, run);
    }
}

/// <summary>Takes <c>erp-finance.posting-rejected.v1</c>: Finance refused. The run stays approved and shows why; it can be sent again.</summary>
public sealed class PostingRejectedHandler(IRepository<PayrollRun> runs) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<PostingRejected>();
        if (await LedgerAnswers.FindAsync(runs, answer.Document, answer.CompanyCode, ct) is { } run) run.LedgerRefused(answer.Document.Version, answer.Code, answer.Reason);
    }
}

internal static class LedgerAnswers
{
    /// <summary>The run an answer is about, or null for another module's document, a run that is gone, or a malformed answer.</summary>
    public static async Task<PayrollRun?> FindAsync(IRepository<PayrollRun> runs, DocumentRef? reference, string? company, CancellationToken ct, bool withPayslips = false)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || reference.DocumentType != LedgerRequests.DocumentType || string.IsNullOrWhiteSpace(company)) return null;
        var parts = reference.DocumentId?.Split('-');
        if (parts is not [var code, var year, var month] || !int.TryParse(year, out var y) || !int.TryParse(month, out var m)) return null;
        if (!string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await runs.FirstOrDefaultAsync(new RunOfMonthSpec(code.ToUpperInvariant(), y, m, withPayslips), ct);
    }
}
