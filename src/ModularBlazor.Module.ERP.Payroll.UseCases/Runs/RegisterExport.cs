using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;

namespace ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

public sealed record ExportDto(string FileName, byte[] Content);

/// <summary>
/// The payroll register of a run as a workbook: one sheet with every payslip (a column per component), one with the social insurance figures per employee and one with the income tax
/// figures per employee, for the returns. National ids and insurance numbers are not here: HR holds them and payroll never does, so the returns join them by employee number.
/// </summary>
public static class RegisterExport
{
    public static ExportDto Build(PayrollRun run, bool arabic)
    {
        var sheets = Sheets(run, arabic);
        return new ExportDto($"payroll-{run.CompanyCode}-{run.Year}-{run.Month:00}.xlsx", WorkbookWriter.Write(sheets, arabic));
    }

    public static IReadOnlyList<Sheet> Sheets(PayrollRun run, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var slips = run.Payslips.OrderBy(p => p.EmployeeNumber).ToList();
        var title = $"{T("Payroll register", "كشف الرواتب")} - {run.CompanyCode} - {run.Year}-{run.Month:00} - {T(StatusEn(run.Status), StatusAr(run.Status))} - {run.Currency}";
        string Name(Payslip p) => arabic ? p.EmployeeNameAr : p.EmployeeNameEn;

        // Register: a column for each component, in the order they first appear (earnings and deductions as the structures list them, overtime last).
        var codes = slips.SelectMany(p => p.Lines).GroupBy(l => l.Code).Select(g => (Code: g.Key, Line: g.First())).ToList();
        object?[] Header(IEnumerable<string> head) => [.. head];
        var registerHead = new List<string> { T("Employee", "رقم الموظف"), T("Name", "الاسم"), T("Structure", "الهيكل"), T("Days paid", "الأيام المدفوعة"), T("Unpaid days", "أيام بدون أجر"), T("Overtime hours", "ساعات إضافية") };
        registerHead.AddRange(codes.Select(c => (arabic ? c.Line.NameAr : c.Line.NameEn) + " (" + c.Code + ")"));
        registerHead.AddRange([T("Gross", "الإجمالي"), T("Taxable", "الخاضع للضريبة"), T("Insurable", "الخاضع للتأمين"), T("Deductions", "الاستقطاعات"),
            T("Insurance (employee)", "التأمين (العامل)"), T("Insurance (employer)", "التأمين (صاحب العمل)"), T("Income tax", "ضريبة الدخل"), T("Net pay", "صافي الراتب"), T("Warning", "تحذير")]);

        var register = new List<SheetRow> { new([title], true), new([]), new(Header(registerHead), true) };
        foreach (var p in slips)
        {
            var cells = new List<object?> { p.EmployeeNumber, Name(p), p.StructureCode, p.PayableDays, p.UnpaidDays, p.OvertimeHours };
            cells.AddRange(codes.Select(c => p.Lines.FirstOrDefault(l => l.Code == c.Code) is { } line ? (object)line.Amount : null));
            cells.AddRange([p.Gross, p.Taxable, p.Insurable, p.Deductions, p.EmployeeInsurance, p.EmployerInsurance, p.IncomeTax, p.NetPay, p.Warning]);
            register.Add(new([.. cells]));
        }
        var totals = new List<object?> { T("Total", "الإجمالي"), null, null, null, null, null };
        totals.AddRange(codes.Select(c => (object?)slips.Sum(p => p.Lines.Where(l => l.Code == c.Code).Sum(l => l.Amount))));
        totals.AddRange([run.Gross, slips.Sum(p => p.Taxable), slips.Sum(p => p.Insurable), run.Deductions, run.EmployeeInsurance, run.EmployerInsurance, run.IncomeTax, run.NetPay, null]);
        register.Add(new([.. totals], true));

        var insurance = new List<SheetRow>
        {
            new([title], true), new([]),
            new(Header([T("Employee", "رقم الموظف"), T("Name", "الاسم"), T("Insurance wage", "الأجر التأميني"), T("Employee share", "حصة العامل"), T("Employer share", "حصة صاحب العمل"), T("Total", "الإجمالي")]), true)
        };
        insurance.AddRange(slips.Select(p => new SheetRow([p.EmployeeNumber, Name(p), p.InsuranceWage, p.EmployeeInsurance, p.EmployerInsurance, p.EmployeeInsurance + p.EmployerInsurance])));
        insurance.Add(new([T("Total", "الإجمالي"), null, slips.Sum(p => p.InsuranceWage), run.EmployeeInsurance, run.EmployerInsurance, run.EmployeeInsurance + run.EmployerInsurance], true));

        var tax = new List<SheetRow>
        {
            new([title], true), new([]),
            new(Header([T("Employee", "رقم الموظف"), T("Name", "الاسم"), T("Taxable pay", "الأجر الخاضع للضريبة"), T("Employee insurance", "تأمين العامل"), T("Income tax", "ضريبة الدخل")]), true)
        };
        tax.AddRange(slips.Select(p => new SheetRow([p.EmployeeNumber, Name(p), p.Taxable, p.EmployeeInsurance, p.IncomeTax])));
        tax.Add(new([T("Total", "الإجمالي"), null, slips.Sum(p => p.Taxable), run.EmployeeInsurance, run.IncomeTax], true));

        return [new(T("Register", "الكشف"), register), new(T("Insurance", "التأمينات"), insurance), new(T("Income tax", "ضريبة الدخل"), tax)];
    }

    private static string StatusEn(RunStatus s) => s switch { RunStatus.Approved => "Approved", RunStatus.Posted => "Posted", RunStatus.Calculated => "Calculated, not approved", _ => "Draft" };

    private static string StatusAr(RunStatus s) => s switch { RunStatus.Approved => "معتمدة", RunStatus.Posted => "مرحّلة", RunStatus.Calculated => "محسوبة وغير معتمدة", _ => "مسودة" };
}

public sealed record ExportRegisterQuery(string Company, int Year, int Month, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportRegisterHandler(IReadRepository<PayrollRun> runs) : IQueryHandler<ExportRegisterQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportRegisterQuery query, CancellationToken ct)
    {
        if (RunKeys.Check(query.Year, query.Month) is { } problem) return Result<ExportDto>.Invalid(problem);
        var run = await runs.FirstOrDefaultAsync(new RunOfMonthSpec(query.Company.Trim().ToUpperInvariant(), query.Year, query.Month), ct);
        if (run is null) return Result<ExportDto>.NotFound($"There is no payroll run for {query.Year}-{query.Month:00}.");
        if (run.Status == RunStatus.Draft) return Result<ExportDto>.Conflict("Calculate the run first: there is nothing to export yet.");
        return RegisterExport.Build(run, query.Arabic);
    }
}
