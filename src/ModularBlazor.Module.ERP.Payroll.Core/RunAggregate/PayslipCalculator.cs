using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;

/// <summary>What the calculation of one month reads: everything is passed in, so the same inputs always give the same payslip.</summary>
public sealed record PayslipInputs(
    EmployeeCopy Employee, int Year, int Month, IReadOnlyList<EmployeePay> PayRows, IReadOnlyList<SalaryStructure> Structures, IReadOnlyList<SalaryComponent> Components,
    AttendanceCopy? Attendance, IReadOnlyList<InsuranceRule> InsuranceRules, IReadOnlyList<TaxRule> TaxRules, SettingsValues Settings);

/// <summary>
/// Works out one employee's payslip for a month. The rules, all of them in the README:
/// the pay row in force on the last day employed in the month is used; the earnings are cut to the days paid (a month counts as <c>DaysInMonth</c> days, less the days
/// employed outside the month, unpaid leave and, if set, absence); overtime is paid on the hourly rate of the month's full gross; insurance and tax follow the rows in force that day.
/// A problem never throws: it becomes the payslip's warning, so the run still shows everyone.
/// </summary>
public static class PayslipCalculator
{
    public static bool WasEmployedIn(EmployeeCopy e, int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return e.HireDate <= last && (e.LeftOn is null || e.LeftOn >= first);
    }

    public static Payslip Calculate(PayslipInputs x)
    {
        var e = x.Employee;
        var first = new DateOnly(x.Year, x.Month, 1);
        var monthEnd = first.AddMonths(1).AddDays(-1);
        var from = e.HireDate > first ? e.HireDate : first;
        var to = e.LeftOn is { } left && left < monthEnd ? left : monthEnd;
        var employed = to.DayNumber - from.DayNumber + 1;
        var s = x.Settings;
        var warnings = new List<string>();

        Payslip Empty(string structure, DateOnly? payFrom, int? payVersion, string warning) =>
            Payslip.Create(e.Number, e.NameEn, e.NameAr, structure, payFrom, payVersion, employed, 0, 0, 0, x.Attendance?.Revision, [], 0, 0, 0, 0, warning, e.DepartmentUnitId, e.DepartmentPath);

        var row = x.PayRows.Where(p => p.EffectiveFrom <= to).OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
        if (row is null) return Empty("", null, null, $"No pay is set on {to:yyyy-MM-dd}.");
        var structure = x.Structures.FirstOrDefault(st => st.Code == row.StructureCode);
        if (structure is null) return Empty(row.StructureCode, row.EffectiveFrom, row.Version, $"The structure {row.StructureCode} does not exist.");

        PayBreakdown full;
        try
        {
            var all = x.Components.ToDictionary(c => c.Code);
            var used = new List<SalaryComponent>();
            foreach (var line in structure.Lines)
            {
                if (!all.TryGetValue(line.ComponentCode, out var component)) return Empty(row.StructureCode, row.EffectiveFrom, row.Version, $"The structure uses {line.ComponentCode}, which no longer exists.");
                used.Add(component);
            }
            var defaults = structure.Lines.ToDictionary(l => l.ComponentCode, l => l.DefaultAmount);
            full = PayCalculator.Calculate(used, code => row.AmountOf(code) ?? defaults.GetValueOrDefault(code));
        }
        catch (DomainException ex)
        {
            return Empty(row.StructureCode, row.EffectiveFrom, row.Version, ex.Message);
        }

        // Attendance.
        var att = x.Attendance;
        if (att is null && s.RequireAttendance) warnings.Add("The attendance totals of this month have not arrived from HR.");
        var unpaid = (att?.UnpaidLeaveDays ?? 0) + (s.DeductAbsence ? att?.AbsenceDays ?? 0 : 0);
        var inMonth = Math.Min(s.DaysInMonth, (decimal)employed * s.DaysInMonth / DateTime.DaysInMonth(x.Year, x.Month));
        var payable = Math.Max(0, inMonth - unpaid);
        var factor = decimal.Round(payable / s.DaysInMonth, 6);

        var lines = new List<PayslipLine>();
        foreach (var line in full.Lines)
        {
            var amount = line.Kind == ComponentKind.Earning ? Rules.Pay(line.Amount * factor) : line.Amount;
            lines.Add(new PayslipLine(line.Code, line.NameEn, line.NameAr, SalaryName(line.Kind), amount, line.IsTaxable, line.IsInsurable));
        }
        var overtimeHours = att?.OvertimeHours ?? 0;
        if (overtimeHours > 0 && s.OvertimeMultiplier > 0)
        {
            var hourly = full.Gross / s.DaysInMonth / s.HoursPerDay;
            lines.Add(new PayslipLine("OVERTIME", "Overtime", "عمل إضافي", "earning", Rules.Pay(overtimeHours * hourly * s.OvertimeMultiplier), true, false));
        }

        var gross = lines.Where(l => l.Kind == "earning").Sum(l => l.Amount);
        var taxable = lines.Where(l => l.Kind == "earning" && l.IsTaxable).Sum(l => l.Amount);
        var insurable = lines.Where(l => l.Kind == "earning" && l.IsInsurable).Sum(l => l.Amount);

        // Statutory rules in force on the last day employed.
        var insuranceRule = x.InsuranceRules.Where(r => r.EffectiveFrom <= to).OrderByDescending(r => r.EffectiveFrom).FirstOrDefault();
        var taxRule = x.TaxRules.Where(r => r.EffectiveFrom <= to).OrderByDescending(r => r.EffectiveFrom).FirstOrDefault();
        var insurance = new InsuranceAmounts(0, 0, 0);
        if (insuranceRule is not null) insurance = StatutoryCalculator.Insurance(insuranceRule, insurable, row.IsInsured);
        else if (row.IsInsured && insurable > 0) warnings.Add($"No insurance table is in force on {to:yyyy-MM-dd}.");
        decimal tax = 0;
        if (taxRule is not null) tax = StatutoryCalculator.MonthlyTax(taxRule, taxable, insurance.Employee);
        else warnings.Add($"No tax table is in force on {to:yyyy-MM-dd}.");

        var slip = Payslip.Create(e.Number, e.NameEn, e.NameAr, row.StructureCode, row.EffectiveFrom, row.Version, employed, payable, unpaid, overtimeHours, att?.Revision, lines,
            insurance.Wage, insurance.Employee, insurance.Employer, tax, null, e.DepartmentUnitId, e.DepartmentPath);
        if (slip.NetPay < 0) warnings.Add("The deductions are more than the pay.");
        return warnings.Count == 0 ? slip : Payslip.Create(e.Number, e.NameEn, e.NameAr, row.StructureCode, row.EffectiveFrom, row.Version, employed, payable, unpaid, overtimeHours, att?.Revision, lines,
            insurance.Wage, insurance.Employee, insurance.Employer, tax, string.Join(" ", warnings), e.DepartmentUnitId, e.DepartmentPath);
    }

    private static string SalaryName(ComponentKind kind) => kind == ComponentKind.Deduction ? "deduction" : "earning";
}
