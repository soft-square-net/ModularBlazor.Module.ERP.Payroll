using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

public sealed record PayslipSummaryDto(
    string EmployeeNumber, string EmployeeNameEn, string EmployeeNameAr, string StructureCode, decimal Gross, decimal Deductions, decimal EmployeeInsurance, decimal EmployerInsurance,
    decimal IncomeTax, decimal NetPay, decimal UnpaidDays, decimal OvertimeHours, string? Warning)
{
    public static PayslipSummaryDto Of(Payslip p) => new(p.EmployeeNumber, p.EmployeeNameEn, p.EmployeeNameAr, p.StructureCode, p.Gross, p.Deductions, p.EmployeeInsurance, p.EmployerInsurance,
        p.IncomeTax, p.NetPay, p.UnpaidDays, p.OvertimeHours, p.Warning);
}

public sealed record PayslipLineDto(string Code, string NameEn, string NameAr, string Kind, decimal Amount, bool IsTaxable, bool IsInsurable);

public sealed record PayslipDto(
    string CompanyCode, int Year, int Month, string Currency, string EmployeeNumber, string EmployeeNameEn, string EmployeeNameAr, string StructureCode, DateOnly? PayFrom,
    int DaysEmployed, decimal PayableDays, decimal UnpaidDays, decimal OvertimeHours, int? AttendanceRevision, IReadOnlyList<PayslipLineDto> Lines,
    decimal Gross, decimal Taxable, decimal Insurable, decimal Deductions, decimal InsuranceWage, decimal EmployeeInsurance, decimal EmployerInsurance, decimal IncomeTax, decimal NetPay,
    string? Warning, string RunStatus);

/// <summary>A run with its totals. <c>Payslips</c> is empty in the list of runs.</summary>
public sealed record RunDto(
    string CompanyCode, int Year, int Month, string Status, string Currency, int DaysInMonth, decimal HoursPerDay, decimal OvertimeMultiplier, bool DeductAbsence, bool RequireAttendance,
    bool RequireSecondApprover, DateTimeOffset? CalculatedAt, string? CalculatedBy, DateTimeOffset? ApprovedAt, string? ApprovedBy, int PayslipCount, bool HasWarnings,
    decimal Gross, decimal Deductions, decimal EmployeeInsurance, decimal EmployerInsurance, decimal IncomeTax, decimal NetPay, IReadOnlyList<PayslipSummaryDto> Payslips, int Version,
    string LedgerStatus = "none", string? LedgerEntry = null, string? LedgerCode = null, string? LedgerReason = null)
{
    public static RunDto Of(PayrollRun r, bool withPayslips) => new(r.CompanyCode, r.Year, r.Month, r.Status.ToString().ToLowerInvariant(), r.Currency, r.DaysInMonth, r.HoursPerDay,
        r.OvertimeMultiplier, r.DeductAbsence, r.RequireAttendance, r.RequireSecondApprover, r.CalculatedAt, r.CalculatedBy, r.ApprovedAt, r.ApprovedBy, r.Payslips.Count, r.HasWarnings,
        r.Gross, r.Deductions, r.EmployeeInsurance, r.EmployerInsurance, r.IncomeTax, r.NetPay, withPayslips ? [.. r.Payslips.OrderBy(p => p.EmployeeNumber).Select(PayslipSummaryDto.Of)] : [], r.Version,
        r.LedgerStatus.ToString().ToLowerInvariant(), r.LedgerEntry, r.LedgerCode, r.LedgerReason);
}

internal static class RunKeys
{
    public static ValidationError? Check(int year, int month) =>
        year is < 2000 or > 2100 ? new ValidationError("year", "The year is between 2000 and 2100.")
        : month is < 1 or > 12 ? new ValidationError("month", "The month is 1 to 12.") : null;
}

public sealed record ListRunsQuery(string Company) : IQuery<Result<IReadOnlyList<RunDto>>>;

public sealed class ListRunsHandler(IReadRepository<PayrollRun> runs, CompanyDirectory companies) : IQueryHandler<ListRunsQuery, Result<IReadOnlyList<RunDto>>>
{
    public async ValueTask<Result<IReadOnlyList<RunDto>>> Handle(ListRunsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<RunDto>>();
        var all = await runs.ListAsync(new RunsOfCompanySpec(company.Value.Code), ct);
        return Result<IReadOnlyList<RunDto>>.Success([.. all.Select(r => RunDto.Of(r, false))]);
    }
}

public sealed record GetRunQuery(string Company, int Year, int Month) : IQuery<Result<RunDto>>;

public sealed class GetRunHandler(IReadRepository<PayrollRun> runs) : IQueryHandler<GetRunQuery, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(GetRunQuery query, CancellationToken ct)
    {
        if (RunKeys.Check(query.Year, query.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(query.Company.Trim().ToUpperInvariant(), query.Year, query.Month), ct);
        return run is null ? Result<RunDto>.NotFound($"There is no payroll run for {query.Year}-{query.Month:00}.") : RunDto.Of(run, true);
    }
}

public sealed record GetPayslipQuery(string Company, int Year, int Month, string Employee) : IQuery<Result<PayslipDto>>;

public sealed class GetPayslipHandler(IReadRepository<PayrollRun> runs) : IQueryHandler<GetPayslipQuery, Result<PayslipDto>>
{
    public async ValueTask<Result<PayslipDto>> Handle(GetPayslipQuery query, CancellationToken ct)
    {
        if (RunKeys.Check(query.Year, query.Month) is { } problem) return Result<PayslipDto>.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(query.Company.Trim().ToUpperInvariant(), query.Year, query.Month), ct);
        if (run is null) return Result<PayslipDto>.NotFound($"There is no payroll run for {query.Year}-{query.Month:00}.");
        var number = query.Employee.Trim().ToUpperInvariant();
        if (run.Payslips.FirstOrDefault(p => p.EmployeeNumber == number) is not { } p) return Result<PayslipDto>.NotFound($"{number} has no payslip in this run.");
        return new PayslipDto(run.CompanyCode, run.Year, run.Month, run.Currency, p.EmployeeNumber, p.EmployeeNameEn, p.EmployeeNameAr, p.StructureCode, p.PayFrom, p.DaysEmployed,
            p.PayableDays, p.UnpaidDays, p.OvertimeHours, p.AttendanceRevision, [.. p.Lines.Select(l => new PayslipLineDto(l.Code, l.NameEn, l.NameAr, l.Kind, l.Amount, l.IsTaxable, l.IsInsurable))],
            p.Gross, p.Taxable, p.Insurable, p.Deductions, p.InsuranceWage, p.EmployeeInsurance, p.EmployerInsurance, p.IncomeTax, p.NetPay, p.Warning, run.Status.ToString().ToLowerInvariant());
    }
}

public sealed record OpenRunCommand(string Company, int Year, int Month) : ICommand<Result<RunDto>>;

/// <summary>Opens the run of a month (one per company and month). A month that has not begun cannot be run.</summary>
public sealed class OpenRunHandler(IRepository<PayrollRun> runs, CompanyDirectory companies, TimeProvider clock) : ICommandHandler<OpenRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(OpenRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, RunDto>();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (new DateOnly(command.Year, command.Month, 1) > today) return Result<RunDto>.Invalid(new ValidationError("month", "A month that has not begun cannot be paid."));
        if (await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company.Value.Code, command.Year, command.Month, false), ct) is not null)
            return Result<RunDto>.Conflict($"There is already a payroll run for {command.Year}-{command.Month:00}.");
        var run = PayrollRun.Open(company.Value.Code, command.Year, command.Month, company.Value.BaseCurrency);
        await runs.AddAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

public sealed record CalculateRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>Works out every payslip of the month again from the current pay, attendance, rules and settings. Not after approval.</summary>
public sealed class CalculateRunHandler(
    IRepository<PayrollRun> runs, IReadRepository<EmployeeCopy> employees, IReadRepository<EmployeePay> pay, IReadRepository<SalaryStructure> structures,
    IReadRepository<SalaryComponent> components, IReadRepository<AttendanceCopy> attendance, IReadRepository<InsuranceRule> insurance, IReadRepository<TaxRule> tax,
    IReadRepository<PayrollSettings> settings, IAccessScopes access, TimeProvider clock) : ICommandHandler<CalculateRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(CalculateRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company, command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no payroll run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status is RunStatus.Approved or RunStatus.Posted) return Result<RunDto>.Conflict("An approved run is locked and cannot be calculated again.");

        var values = (await settings.FirstOrDefaultAsync(new PayrollSettingsOfCompanySpec(company), ct))?.Values ?? SettingsValues.Defaults;
        var payRows = (await pay.ListAsync(new PayOfCompanySpec(company), ct)).GroupBy(p => p.EmployeeNumber).ToDictionary(g => g.Key, g => (IReadOnlyList<EmployeePay>)[.. g]);
        var structureList = await structures.ListAsync(new StructuresOfCompanySpec(company), ct);
        var componentList = await components.ListAsync(new ComponentsOfCompanySpec(company), ct);
        var attendanceByEmployee = (await attendance.ListAsync(new AttendanceCopyOfMonthSpec(company, command.Year, command.Month), ct)).ToDictionary(a => a.EmployeeNumber);
        var insuranceRules = await insurance.ListAsync(new InsuranceRulesOfCompanySpec(company), ct);
        var taxRules = await tax.ListAsync(new TaxRulesOfCompanySpec(company), ct);

        var slips = new List<Payslip>();
        foreach (var employee in (await employees.ListAsync(new AllEmployeeCopiesSpec(company), ct)).Where(e => PayslipCalculator.WasEmployedIn(e, command.Year, command.Month)))
            slips.Add(PayslipCalculator.Calculate(new PayslipInputs(employee, command.Year, command.Month, payRows.GetValueOrDefault(employee.Number, []), structureList, componentList,
                attendanceByEmployee.GetValueOrDefault(employee.Number), insuranceRules, taxRules, values)));

        run.Calculate(values, slips, access.UserId, clock.GetUtcNow());
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }
}

public sealed record ApproveRunCommand(string Company, int Year, int Month, int Version) : ICommand<Result<RunDto>>;

/// <summary>
/// Approves a calculated run, after checking that nothing it was worked out from has changed since: the attendance revisions and the pay rows used.
/// If something has, the run must be calculated again.
/// </summary>
public sealed class ApproveRunHandler(
    IRepository<PayrollRun> runs, IReadRepository<EmployeeCopy> employees, IReadRepository<EmployeePay> pay, IReadRepository<AttendanceCopy> attendance,
    IAccessScopes access, TimeProvider clock) : ICommandHandler<ApproveRunCommand, Result<RunDto>>
{
    public async ValueTask<Result<RunDto>> Handle(ApproveRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result<RunDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(company, command.Year, command.Month), ct);
        if (run is null) return Result<RunDto>.NotFound($"There is no payroll run for {command.Year}-{command.Month:00}.");
        if (run.Version != command.Version) return Result<RunDto>.Conflict(Stale.Message("The run"));
        if (run.Status != RunStatus.Calculated) return Result<RunDto>.Conflict(run.Status == RunStatus.Draft ? "Calculate the run first." : "The run is already approved.");

        var changed = await ChangedSinceAsync(run, company, ct);
        if (changed.Count > 0) return Result<RunDto>.Conflict($"Pay or attendance changed after the calculation for {string.Join(", ", changed)}. Calculate the run again.");

        run.Approve(access.UserId, clock.GetUtcNow());
        await runs.UpdateAsync(run, ct);
        return RunDto.Of(run, true);
    }

    private async Task<List<string>> ChangedSinceAsync(PayrollRun run, string company, CancellationToken ct)
    {
        var attendanceNow = (await attendance.ListAsync(new AttendanceCopyOfMonthSpec(company, run.Year, run.Month), ct)).ToDictionary(a => a.EmployeeNumber);
        var payNow = (await pay.ListAsync(new PayOfCompanySpec(company), ct)).GroupBy(p => p.EmployeeNumber).ToDictionary(g => g.Key, g => g.ToList());
        var employeesNow = (await employees.ListAsync(new AllEmployeeCopiesSpec(company), ct)).ToDictionary(e => e.Number);
        var monthEnd = new DateOnly(run.Year, run.Month, 1).AddMonths(1).AddDays(-1);
        var changed = new List<string>();
        foreach (var slip in run.Payslips)
        {
            var attendanceRevision = attendanceNow.TryGetValue(slip.EmployeeNumber, out var a) ? a.Revision : (int?)null;
            var reference = employeesNow.TryGetValue(slip.EmployeeNumber, out var e) && e.LeftOn is { } left && left < monthEnd ? left : monthEnd;
            var row = payNow.GetValueOrDefault(slip.EmployeeNumber)?.Where(p => p.EffectiveFrom <= reference).OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
            if (attendanceRevision != slip.AttendanceRevision || row?.EffectiveFrom != slip.PayFrom || row?.Version != slip.PayVersion) changed.Add(slip.EmployeeNumber);
        }
        return changed;
    }
}

public sealed record DeleteRunCommand(string Company, int Year, int Month) : ICommand<Result>;

/// <summary>Discards a run that is not approved.</summary>
public sealed class DeleteRunHandler(IRepository<PayrollRun> runs) : ICommandHandler<DeleteRunCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteRunCommand command, CancellationToken ct)
    {
        if (RunKeys.Check(command.Year, command.Month) is { } problem) return Result.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(command.Company.Trim().ToUpperInvariant(), command.Year, command.Month), ct);
        if (run is null) return Result.NotFound($"There is no payroll run for {command.Year}-{command.Month:00}.");
        if (run.Status is RunStatus.Approved or RunStatus.Posted) return Result.Conflict("An approved run is kept.");
        await runs.DeleteAsync(run, ct);
        return Result.Success();
    }
}
