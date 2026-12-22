using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;

namespace ModularBlazor.Module.ERP.Payroll.UnitTests;

/// <summary>Illustrative figures, as in the statutory tests: they check the arithmetic, not the law.</summary>
public sealed class PayslipRules
{
    private static readonly DateOnly Jan = new(2027, 1, 1);

    private static SalaryComponent Basic() => SalaryComponent.Create("hq", "basic", new ComponentDetails("Basic", null, ComponentKind.Earning, CalculationKind.Fixed, null, 0, null, true, true));
    private static SalaryComponent Housing() => SalaryComponent.Create("hq", "housing", new ComponentDetails("Housing", null, ComponentKind.Earning, CalculationKind.Percent, "basic", 20, null, true, false));
    private static SalaryComponent Loan() => SalaryComponent.Create("hq", "loan", new ComponentDetails("Loan", null, ComponentKind.Deduction, CalculationKind.Fixed, null, 0, null, false, false));

    private static SalaryStructure Staff() => SalaryStructure.Create("hq", "staff", "Staff", null, [new("basic", null), new("housing", null), new("loan", null)]);

    private static EmployeePay Pay(decimal basic = 6000, decimal loan = 300, bool insured = true, DateOnly? from = null) =>
        EmployeePay.Create("hq", "e-001", from ?? Jan, "staff", [new("basic", basic), new("loan", loan)], insured);

    private static EmployeeCopy Employee(DateOnly? hired = null, DateOnly? left = null) =>
        EmployeeCopy.Create("hq", "e-001", "Mona", "منى", left is null ? "active" : "left", hired ?? new DateOnly(2020, 1, 1), left, 1);

    private static readonly InsuranceRule Insurance = InsuranceRule.Create("hq", Jan, 2300, 14500, 11, 18.75m);
    private static readonly TaxRule Tax = TaxRule.Create("hq", Jan, 20000, [new(40000, 0), new(55000, 10), new(null, 15)]);

    private static SettingsValues Settings(bool requireAttendance = false, bool deductAbsence = true, decimal overtime = 1.35m) =>
        SettingsValues.Defaults with { RequireAttendance = requireAttendance, DeductAbsence = deductAbsence, OvertimeMultiplier = overtime };

    private static AttendanceCopy Attendance(decimal unpaid = 0, decimal absence = 0, decimal overtime = 0, int revision = 1) =>
        AttendanceCopy.Create("hq", "e-001", 2027, 6, 21, absence, 0, overtime, unpaid, revision);

    private static Payslip Run(
        EmployeeCopy? employee = null, EmployeePay[]? rows = null, AttendanceCopy? attendance = null, SettingsValues? settings = null, bool insuranceTable = true, bool taxTable = true,
        int year = 2027, int month = 6, SalaryStructure[]? structures = null) =>
        PayslipCalculator.Calculate(new PayslipInputs(employee ?? Employee(), year, month, rows ?? [Pay()], structures ?? [Staff()], [Basic(), Housing(), Loan()], attendance,
            insuranceTable ? [Insurance] : [], taxTable ? [Tax] : [], settings ?? Settings()));

    [Fact]
    public void AFullMonthIsTheStructureThenInsuranceAndTax()
    {
        var p = Run();

        p.Lines.Select(l => (l.Code, l.Amount)).ShouldBe([("BASIC", 6000m), ("HOUSING", 1200m), ("LOAN", 300m)]);
        (p.Gross, p.Taxable, p.Insurable, p.Deductions).ShouldBe((7200m, 7200m, 6000m, 300m));
        (p.InsuranceWage, p.EmployeeInsurance, p.EmployerInsurance).ShouldBe((6000m, 660m, 1125m));
        p.IncomeTax.ShouldBe(168.50m); // (7200 - 660) * 12 - 20000 = 58480; 1500 + 522 = 2022; / 12
        p.NetPay.ShouldBe(7200m - 300m - 660m - 168.50m);
        (p.Warning, p.PayableDays, p.DaysEmployed, p.PayFrom, p.PayVersion).ShouldBe((null, 30m, 30, Jan, 0));
    }

    [Fact]
    public void UnpaidLeaveAndAbsenceCutTheEarningsButNotTheDeductions()
    {
        var p = Run(attendance: Attendance(unpaid: 3, absence: 1));

        p.PayableDays.ShouldBe(26m);
        p.UnpaidDays.ShouldBe(4m);
        p.Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(5200m); // 6000 * 26 / 30
        p.Lines.Single(l => l.Code == "HOUSING").Amount.ShouldBe(1040m);
        p.Lines.Single(l => l.Code == "LOAN").Amount.ShouldBe(300m);
        p.Gross.ShouldBe(6240m);
        p.AttendanceRevision.ShouldBe(1);
    }

    [Fact]
    public void AbsenceIsLeftAloneWhenTheCompanyDoesNotDeductIt()
    {
        var p = Run(attendance: Attendance(unpaid: 3, absence: 1), settings: Settings(deductAbsence: false));

        p.PayableDays.ShouldBe(27m);
        p.Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(5400m);
    }

    [Fact]
    public void MoreUnpaidDaysThanTheMonthHasPaysNothing()
    {
        var p = Run(attendance: Attendance(unpaid: 40));

        (p.PayableDays, p.Gross).ShouldBe((0m, 0m));
        p.Lines.Single(l => l.Code == "LOAN").Amount.ShouldBe(300m);
        p.Warning!.ShouldContain("deductions are more than the pay");
    }

    [Fact]
    public void OvertimeIsPaidOnTheHourlyRateOfTheFullGross()
    {
        var p = Run(attendance: Attendance(overtime: 10));

        var line = p.Lines.Single(l => l.Code == "OVERTIME");
        line.Amount.ShouldBe(405m); // 7200 / 30 / 8 = 30 an hour; 10 * 30 * 1.35
        (line.IsTaxable, line.IsInsurable, line.Kind).ShouldBe((true, false, "earning"));
        p.Gross.ShouldBe(7605m);
        Run(attendance: Attendance(overtime: 10), settings: Settings(overtime: 0)).Lines.ShouldNotContain(l => l.Code == "OVERTIME");
    }

    [Fact]
    public void AnEmployeeWhoJoinedMidMonthIsPaidForTheDaysEmployed()
    {
        var p = Run(employee: Employee(hired: new DateOnly(2027, 6, 16)));

        (p.DaysEmployed, p.PayableDays).ShouldBe((15, 15m));
        p.Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(3000m);
    }

    [Fact]
    public void AnEmployeeWhoLeftIsPaidUpToTheLastDayAndWithThePayInForceThen()
    {
        var rows = new[] { Pay(), Pay(basic: 9000, from: new DateOnly(2027, 6, 15)) };

        var p = Run(employee: Employee(left: new DateOnly(2027, 6, 10)), rows: rows);

        (p.DaysEmployed, p.PayFrom).ShouldBe((10, Jan));
        p.Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(2000m); // 6000 * 10 / 30
        Run(rows: rows).Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(9000m); // a full month uses the row in force at its end
    }

    [Fact]
    public void ALongMonthStillCountsAsThirtyDays()
    {
        var p = Run(month: 7);

        (p.DaysEmployed, p.PayableDays).ShouldBe((31, 30m));
        p.Lines.Single(l => l.Code == "BASIC").Amount.ShouldBe(6000m);
    }

    [Fact]
    public void WhoWasEmployedInAMonth()
    {
        PayslipCalculator.WasEmployedIn(Employee(), 2027, 6).ShouldBeTrue();
        PayslipCalculator.WasEmployedIn(Employee(hired: new DateOnly(2027, 6, 30)), 2027, 6).ShouldBeTrue();
        PayslipCalculator.WasEmployedIn(Employee(hired: new DateOnly(2027, 7, 1)), 2027, 6).ShouldBeFalse();
        PayslipCalculator.WasEmployedIn(Employee(left: new DateOnly(2027, 6, 1)), 2027, 6).ShouldBeTrue();
        PayslipCalculator.WasEmployedIn(Employee(left: new DateOnly(2027, 5, 31)), 2027, 6).ShouldBeFalse();
    }

    [Fact]
    public void AProblemBecomesTheWarningOfThatPayslipAndNeverAnException()
    {
        Run(rows: []).Warning.ShouldBe("No pay is set on 2027-06-30.");
        Run(rows: [Pay(from: new DateOnly(2027, 7, 1))]).Warning.ShouldNotBeNull(); // starts after the month
        Run(structures: []).Warning!.ShouldContain("does not exist");
        Run(attendance: null, settings: Settings(requireAttendance: true)).Warning!.ShouldContain("attendance totals");
        Run(insuranceTable: false).Warning!.ShouldContain("No insurance table");
        Run(taxTable: false).Warning!.ShouldContain("No tax table");
        Run(rows: [EmployeePay.Create("hq", "e-001", Jan, "staff", [new("loan", 1)])]).Warning!.ShouldContain("needs an amount");
        Run(rows: [Pay(loan: 90000)]).Warning!.ShouldContain("deductions are more than the pay");
    }

    [Fact]
    public void AnUninsuredEmployeeNeedsNoInsuranceTable()
    {
        var p = Run(rows: [Pay(insured: false)], insuranceTable: false);

        p.Warning.ShouldBeNull();
        (p.EmployeeInsurance, p.EmployerInsurance).ShouldBe((0m, 0m));
        p.IncomeTax.ShouldBe(267.50m); // 7200 * 12 - 20000 = 66400; 1500 + 11400 * 15% = 3210; / 12
    }

    [Fact]
    public void ARunGoesDraftCalculatedApprovedAndThenIsLocked()
    {
        var at = new DateTimeOffset(2027, 7, 3, 0, 0, 0, TimeSpan.Zero);
        var run = PayrollRun.Open(" hq ", 2027, 6, "EGP");
        run.Status.ShouldBe(RunStatus.Draft);
        Should.Throw<DomainException>(() => run.Approve("b", at)); // not calculated

        run.Calculate(Settings(), [Run()], "a", at);
        run.Calculate(Settings(), [Run()], "a", at); // again, as often as needed
        run.Payslips.Count.ShouldBe(1);
        (run.Status, run.Version, run.CompanyCode).ShouldBe((RunStatus.Calculated, 2, "HQ"));
        (run.Gross, run.NetPay, run.EmployerInsurance).ShouldBe((7200m, 7200m - 300m - 660m - 168.50m, 1125m));
        Should.Throw<DomainException>(() => run.Approve("a", at)); // not by the one who calculated it

        run.Approve("b", at);

        (run.Status, run.ApprovedBy).ShouldBe((RunStatus.Approved, "b"));
        Should.Throw<DomainException>(() => run.Calculate(Settings(), [], "a", at));
        Should.Throw<DomainException>(() => run.Approve("c", at));
        Should.Throw<DomainException>(() => run.EnsureCanBeDeleted());
    }

    [Fact]
    public void ARunWithWarningsOrNoPayslipsCannotBeApproved()
    {
        var at = DateTimeOffset.UnixEpoch;
        var empty = PayrollRun.Open("hq", 2027, 6, "EGP");
        empty.Calculate(Settings(), [], "a", at);
        Should.Throw<DomainException>(() => empty.Approve("b", at)).Message.ShouldContain("nothing to approve");

        var warned = PayrollRun.Open("hq", 2027, 6, "EGP");
        warned.Calculate(Settings(), [Run(rows: [])], "a", at);
        warned.HasWarnings.ShouldBeTrue();
        Should.Throw<DomainException>(() => warned.Approve("b", at)).Message.ShouldContain("warnings");
    }

    [Fact]
    public void TheSecondApproverRuleCanBeSwitchedOff()
    {
        var run = PayrollRun.Open("hq", 2027, 6, "EGP");
        run.Calculate(Settings() with { RequireSecondApprover = false }, [Run()], "a", DateTimeOffset.UnixEpoch);

        Should.NotThrow(() => run.Approve("a", DateTimeOffset.UnixEpoch));
    }

    [Theory]
    [InlineData(1999, 6)]
    [InlineData(2027, 0)]
    [InlineData(2027, 13)]
    public void ARunNeedsARealMonth(int year, int month) => Should.Throw<DomainException>(() => PayrollRun.Open("hq", year, month, "EGP"));

    [Fact]
    public void SettingsAreCheckedAndChangedWithTheVersion()
    {
        var s = PayrollSettings.Create("hq", SettingsValues.Defaults);

        (s.CompanyCode, s.DaysInMonth, s.OvertimeMultiplier, s.Version).ShouldBe(("HQ", 30, 1.35m, 0));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { DaysInMonth = 27 }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { DaysInMonth = 32 }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { HoursPerDay = 0 }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { HoursPerDay = 25 }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { OvertimeMultiplier = -1 }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { OvertimeMultiplier = 5.5m }));
        Should.Throw<DomainException>(() => PayrollSettings.Create("hq", SettingsValues.Defaults with { OvertimeMultiplier = 1.355m }));
        s.Update(SettingsValues.Defaults with { DaysInMonth = 31, OvertimeMultiplier = 0 });
        (s.DaysInMonth, s.Version).ShouldBe((31, 1));
    }

    [Fact]
    public void AttendanceCopiesTakeOnlyANewerRevision()
    {
        var a = Attendance(unpaid: 2, revision: 3);

        a.Apply(21, 0, 0, 0, 5, 2).ShouldBeFalse();
        a.Apply(21, 1, 10, 4, 4, 4).ShouldBeTrue();

        (a.UnpaidLeaveDays, a.OvertimeHours, a.Revision, a.CompanyCode, a.EmployeeNumber).ShouldBe((4m, 4m, 4, "HQ", "E-001"));
    }
}
