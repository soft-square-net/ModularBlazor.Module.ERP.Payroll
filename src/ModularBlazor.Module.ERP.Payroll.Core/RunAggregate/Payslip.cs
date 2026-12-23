namespace ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;

/// <summary>One line of a payslip: a component's amount for the month, or overtime. <c>Kind</c> is "earning" or "deduction".</summary>
public sealed record PayslipLine(string Code, string NameEn, string NameAr, string Kind, decimal Amount, bool IsTaxable, bool IsInsurable);

/// <summary>
/// One employee's pay for a month, worked out and kept as it was: the lines, the totals, the statutory deductions and what the calculation was based on. A payslip
/// with a <see cref="Warning"/> is not right yet (for example no pay is set) and keeps its run from being approved.
/// </summary>
public sealed class Payslip
{
    private readonly List<PayslipLine> _lines = [];

    private Payslip() { } // EF Core

    public int Id { get; private set; }
    public string EmployeeNumber { get; private set; } = "";
    public string EmployeeNameEn { get; private set; } = "";
    public string EmployeeNameAr { get; private set; } = "";
    public string StructureCode { get; private set; } = "";

    /// <summary>The department the employee was in when the payslip was worked out (kept, so a later move does not change a closed month).</summary>
    public Guid? DepartmentUnitId { get; private set; }

    public string? DepartmentPath { get; private set; }

    /// <summary>The start date of the pay row used (empty when none is in force).</summary>
    public DateOnly? PayFrom { get; private set; }

    /// <summary>The version of that pay row when it was used, to notice a change made after the calculation.</summary>
    public int? PayVersion { get; private set; }

    /// <summary>Calendar days the employee was employed in the month.</summary>
    public int DaysEmployed { get; private set; }

    /// <summary>Days of the month's count (see the settings) that are paid, after unpaid leave and absence.</summary>
    public decimal PayableDays { get; private set; }

    public decimal UnpaidDays { get; private set; }
    public decimal OvertimeHours { get; private set; }

    /// <summary>The revision of the attendance totals used; empty when none had arrived.</summary>
    public int? AttendanceRevision { get; private set; }

    public decimal Gross { get; private set; }
    public decimal Taxable { get; private set; }
    public decimal Insurable { get; private set; }
    public decimal Deductions { get; private set; }
    public decimal InsuranceWage { get; private set; }
    public decimal EmployeeInsurance { get; private set; }
    public decimal EmployerInsurance { get; private set; }
    public decimal IncomeTax { get; private set; }
    public decimal NetPay { get; private set; }
    public string? Warning { get; private set; }
    public IReadOnlyList<PayslipLine> Lines => _lines;

    public static Payslip Create(
        string number, string nameEn, string nameAr, string structureCode, DateOnly? payFrom, int? payVersion, int daysEmployed, decimal payableDays, decimal unpaidDays, decimal overtimeHours,
        int? attendanceRevision, IReadOnlyList<PayslipLine> lines, decimal insuranceWage, decimal employeeInsurance, decimal employerInsurance, decimal incomeTax, string? warning,
        Guid? departmentUnitId = null, string? departmentPath = null)
    {
        var earnings = lines.Where(l => l.Kind == "earning").ToList();
        var deductions = lines.Where(l => l.Kind == "deduction").Sum(l => l.Amount);
        var slip = new Payslip
        {
            EmployeeNumber = number, EmployeeNameEn = nameEn, EmployeeNameAr = nameAr, StructureCode = structureCode, PayFrom = payFrom, PayVersion = payVersion, DaysEmployed = daysEmployed,
            PayableDays = payableDays, UnpaidDays = unpaidDays, OvertimeHours = overtimeHours, AttendanceRevision = attendanceRevision,
            Gross = earnings.Sum(l => l.Amount), Taxable = earnings.Where(l => l.IsTaxable).Sum(l => l.Amount), Insurable = earnings.Where(l => l.IsInsurable).Sum(l => l.Amount),
            Deductions = deductions, InsuranceWage = insuranceWage, EmployeeInsurance = employeeInsurance, EmployerInsurance = employerInsurance, IncomeTax = incomeTax,
            Warning = warning, DepartmentUnitId = departmentUnitId, DepartmentPath = departmentPath
        };
        slip.NetPay = slip.Gross - deductions - employeeInsurance - incomeTax;
        slip._lines.AddRange(lines);
        return slip;
    }
}
