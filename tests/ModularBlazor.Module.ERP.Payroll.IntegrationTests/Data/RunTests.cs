using System.Text.Json;
using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Payroll.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SettingsAggregate;
using ModularBlazor.Module.ERP.Payroll.Infrastructure.Data;
using ModularBlazor.Module.ERP.Payroll.UseCases;
using ModularBlazor.Module.ERP.Payroll.UseCases.Attendance;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;
using ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

namespace ModularBlazor.Module.ERP.Payroll.IntegrationTests.Data;

/// <summary>Payroll runs in a real database: opening, calculating, approving with its checks, and settings. The figures are illustrations.</summary>
public sealed class RunTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 7, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data));
            return null!;
        }
    }

    private sealed class Fixture(PayrollDbContext context, string? user = "ann")
    {
        public Events Sent { get; } = new();
        public Task<Result<RunDto>> PostAsync(int year, int month, int version) =>
            SaveAsync(new PostRunHandler(Repo<PayrollRun>(), Sent).Handle(new PostRunCommand("hq", year, month, version), Ct));

        private readonly TimeProvider _clock = new Clock();
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private EfRepository<T> Repo<T>() where T : class, IAggregateRoot => new(context);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<RunDto>> OpenAsync(int year, int month) => SaveAsync(new OpenRunHandler(Repo<PayrollRun>(), Companies, _clock).Handle(new OpenRunCommand("hq", year, month), Ct));
        public Task<Result<RunDto>> CalculateAsync(int year, int month, int version) =>
            SaveAsync(new CalculateRunHandler(Repo<PayrollRun>(), Repo<EmployeeCopy>(), Repo<EmployeePay>(), Repo<SalaryStructure>(), Repo<SalaryComponent>(), Repo<AttendanceCopy>(),
                Repo<InsuranceRule>(), Repo<TaxRule>(), Repo<PayrollSettings>(), new Access(user), _clock).Handle(new CalculateRunCommand("hq", year, month, version), Ct));
        public Task<Result<RunDto>> ApproveAsync(int year, int month, int version) =>
            SaveAsync(new ApproveRunHandler(Repo<PayrollRun>(), Repo<EmployeeCopy>(), Repo<EmployeePay>(), Repo<AttendanceCopy>(), new Access(user), _clock)
                .Handle(new ApproveRunCommand("hq", year, month, version), Ct));
        public Task<Result> DeleteAsync(int year, int month) => SaveAsync(new DeleteRunHandler(Repo<PayrollRun>()).Handle(new DeleteRunCommand("hq", year, month), Ct));
        public ValueTask<Result<RunDto>> GetAsync(int year, int month) => new GetRunHandler(Repo<PayrollRun>()).Handle(new GetRunQuery("hq", year, month), Ct);
        public ValueTask<Result<IReadOnlyList<RunDto>>> ListAsync() => new ListRunsHandler(Repo<PayrollRun>(), Companies).Handle(new ListRunsQuery("hq"), Ct);
        public ValueTask<Result<ExportDto>> ExportAsync(int year, int month, bool arabic = false) => new ExportRegisterHandler(Repo<PayrollRun>()).Handle(new ExportRegisterQuery("hq", year, month, arabic), Ct);
        public ValueTask<Result<PayslipDto>> PayslipAsync(int year, int month, string employee) => new GetPayslipHandler(Repo<PayrollRun>()).Handle(new GetPayslipQuery("hq", year, month, employee), Ct);
        public ValueTask<Result<PayrollSettingsDto>> SettingsAsync() => new GetPayrollSettingsHandler(Repo<PayrollSettings>(), Companies).Handle(new GetPayrollSettingsQuery("hq"), Ct);
        public Task<Result<PayrollSettingsDto>> SaveSettingsAsync(int? version, int days = 30, decimal overtime = 1.35m, bool requireAttendance = true) =>
            SaveAsync(new SavePayrollSettingsHandler(Repo<PayrollSettings>(), Companies).Handle(
                new SavePayrollSettingsCommand("hq", version, new PayrollSettingsInput(days, 8, overtime, true, requireAttendance, true)), Ct));
    }

    /// <summary>HQ (EGP), tables in force, a structure, and employees: E-001 paid in full, E-002 left in May (not in June), E-003 hired in July (not in June), E-004 with no pay yet.</summary>
    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Mona Adel", "منى عادل", "active", new DateOnly(2020, 1, 1), null, 1, PressUnit, "/hq/press"));
        context.Add(EmployeeCopy.Create("HQ", "E-002", "Omar Said", "عمر سعيد", "left", new DateOnly(2020, 1, 1), new DateOnly(2027, 5, 20), 1));
        context.Add(EmployeeCopy.Create("HQ", "E-003", "Sara Nabil", "سارة نبيل", "active", new DateOnly(2027, 7, 1), null, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-004", "Ali Hany", "علي هاني", "active", new DateOnly(2026, 1, 1), null, 1));
        context.Add(SalaryComponent.Create("HQ", "basic", new ComponentDetails("Basic", null, ComponentKind.Earning, CalculationKind.Fixed, null, 0, null, true, true)));
        context.Add(SalaryComponent.Create("HQ", "housing", new ComponentDetails("Housing", null, ComponentKind.Earning, CalculationKind.Percent, "basic", 20, null, true, false)));
        context.Add(SalaryComponent.Create("HQ", "loan", new ComponentDetails("Loan", null, ComponentKind.Deduction, CalculationKind.Fixed, null, 0, null, false, false)));
        context.Add(SalaryStructure.Create("HQ", "staff", "Staff", null, [new("basic", null), new("housing", null), new("loan", 0)]));
        context.Add(EmployeePay.Create("HQ", "E-001", new DateOnly(2027, 1, 1), "staff", [new("basic", 6000), new("loan", 300)]));
        context.Add(EmployeePay.Create("HQ", "E-002", new DateOnly(2027, 1, 1), "staff", [new("basic", 4000)]));
        context.Add(InsuranceRule.Create("HQ", new DateOnly(2027, 1, 1), 2300, 14500, 11, 18.75m));
        context.Add(TaxRule.Create("HQ", new DateOnly(2027, 1, 1), 20000, [new(40000, 0), new(55000, 10), new(null, 15)]));
        await context.SaveChangesAsync(Ct);
    }

    private static async Task HearAsync(PayrollDbContext context, AttendanceClosed a)
    {
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), "erp-hr.attendance-closed.v1", "t", "attendance", DateTimeOffset.UnixEpoch, "test", "erp-hr",
            JsonSerializer.SerializeToElement(a, IntegrationEnvelope.JsonOptions));
        await new AttendanceClosedHandler(new EfRepository<AttendanceCopy>(context)).HandleAsync(envelope, Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static AttendanceClosed June(string employee, decimal unpaid, int revision, decimal overtime = 0) =>
        new("hq", employee, 2027, 6, 21, 0, 0, overtime, unpaid, revision);

    [Fact]
    public async Task AttendanceEventsMakeAndReplaceTheCopyAndAnOlderRevisionIsIgnored()
    {
        await SeedAsync("u1");
        await using var context = database.For("u1");

        await HearAsync(context, June("e-001", 2, 1));
        await HearAsync(context, June("E-001", 5, 3));
        await HearAsync(context, June("E-001", 9, 2));

        var copy = context.Attendance.Single();
        (copy.EmployeeNumber, copy.UnpaidLeaveDays, copy.Revision).ShouldBe(("E-001", 5m, 3));
    }

    [Fact]
    public async Task ARunIsOpenedOncePerMonthAndNeverForAMonthThatHasNotBegun()
    {
        await SeedAsync("u2");
        await using var context = database.For("u2");
        var f = new Fixture(context);

        var opened = await f.OpenAsync(2027, 6);
        var again = await f.OpenAsync(2027, 6);
        var future = await f.OpenAsync(2027, 8);
        var bad = await f.OpenAsync(2027, 13);

        (opened.Status, opened.Value.Status, opened.Value.Currency, opened.Value.Version).ShouldBe((ResultStatus.Ok, "draft", "EGP", 0));
        (again.Status, future.Status, bad.Status).ShouldBe((ResultStatus.Conflict, ResultStatus.Invalid, ResultStatus.Invalid));
        (await f.OpenAsync(2027, 7)).IsSuccess.ShouldBeTrue(); // the current month
        (await f.ListAsync()).Value.Select(r => r.Month).ShouldBe([7, 6]);
        (await f.GetAsync(2027, 5)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task CalculatingPaysThoseEmployedInTheMonthAndFlagsWhoIsNotRight()
    {
        await SeedAsync("u3");
        await using var context = database.For("u3");
        var f = new Fixture(context);
        await HearAsync(context, June("E-001", 3, 1, overtime: 10));
        await f.OpenAsync(2027, 6);

        var run = (await f.CalculateAsync(2027, 6, 0)).Value;

        run.Status.ShouldBe("calculated");
        run.Payslips.Select(p => p.EmployeeNumber).ShouldBe(["E-001", "E-004"]); // E-002 left in May, E-003 starts in July
        var mona = run.Payslips[0];
        mona.UnpaidDays.ShouldBe(3m);
        mona.Warning.ShouldBeNull();
        (mona.Gross, mona.EmployeeInsurance, mona.EmployerInsurance).ShouldBe((6480m + 405m, 5400m * 0.11m, 5400m * 0.1875m)); // 7200 * 27/30 + overtime; insurable 5400
        run.Payslips[1].Warning.ShouldBe("No pay is set on 2027-06-30.");
        (run.HasWarnings, run.PayslipCount, run.CalculatedBy, run.Version).ShouldBe((true, 2, "ann", 1));
        (await Should.ThrowAsync<DomainException>(async () => await new Fixture(context, "bob").ApproveAsync(2027, 6, 1))).Message.ShouldContain("warnings");
    }

    private static readonly Guid PressUnit = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static async Task AnswerAsync(PayrollDbContext context, string type, object answer, Events? sent = null)
    {
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), type, "t", "payroll-run", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(answer, IntegrationEnvelope.JsonOptions));
        var runs = new EfRepository<PayrollRun>(context);
        if (type == PayrollEvents.EntryPosted) await new EntryPostedHandler(runs, sent ?? new Events()).HandleAsync(envelope, Ct);
        else await new PostingRejectedHandler(runs).HandleAsync(envelope, Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static DocumentRef Doc(int attempt, string id = "HQ-2027-06", string source = "erp-payroll") => new(source, "payroll-run", id, attempt);

    [Fact]
    public async Task PostingSendsOnlyTotalsByRoleAndAnApprovedRunOnly()
    {
        var (context, version) = await ReadyAsync("p1");
        await using var _ = context;
        var ann = new Fixture(context, "ann");
        var bob = new Fixture(context, "bob");
        (await ann.PostAsync(2027, 6, version)).Status.ShouldBe(ResultStatus.Conflict); // not approved yet
        var approved = (await bob.ApproveAsync(2027, 6, version)).Value;

        (await ann.PostAsync(2027, 6, 99)).Status.ShouldBe(ResultStatus.Conflict); // stale
        var posted = await ann.PostAsync(2027, 6, approved.Version);

        posted.IsSuccess.ShouldBeTrue();
        (posted.Value.Status, posted.Value.LedgerStatus).ShouldBe(("approved", "pending"));
        var (type, data) = ann.Sent.Published.ShouldHaveSingleItem();
        type.ShouldBe("erp-payroll.posting-requested.v1");
        var request = data.ShouldBeOfType<PostingRequested>();
        (request.Document.SourceModule, request.Document.DocumentType, request.Document.DocumentId, request.Document.Version).ShouldBe(("erp-payroll", "payroll-run", "HQ-2027-06", 1));
        (request.CompanyCode, request.Date, request.Currency).ShouldBe(("HQ", new DateOnly(2027, 6, 30), "EGP"));
        var lines = request.Lines.ToDictionary(l => l.Role, l => l.Amount);
        lines.Keys.OrderBy(k => k).ShouldBe(["deductions-due", "income-tax-due", "net-pay-due", "salary-expense", "social-insurance-due"]);
        lines["salary-expense"].ShouldBe(lines.Where(l => l.Key != "salary-expense").Sum(l => l.Value)); // debit = credits
        lines["net-pay-due"].ShouldBe(approved.NetPay);
        lines["income-tax-due"].ShouldBe(approved.IncomeTax);
        lines["social-insurance-due"].ShouldBe(approved.EmployeeInsurance + approved.EmployerInsurance);
        lines["deductions-due"].ShouldBe(approved.Deductions);
        request.Lines.ShouldAllBe(l => l.CostCentre == null);
        (await ann.PostAsync(2027, 6, posted.Value.Version)).Status.ShouldBe(ResultStatus.Conflict); // waiting for the answer
        (await new Fixture(context).CalculateAsync(2027, 6, posted.Value.Version)).Status.ShouldBe(ResultStatus.Conflict); // still locked
    }

    [Fact]
    public async Task FinancesAnswerPostsTheRunAndAnOlderOrForeignAnswerChangesNothing()
    {
        var (context, version) = await ReadyAsync("p2");
        await using var _ = context;
        var ann = new Fixture(context, "ann");
        var approved = (await new Fixture(context, "bob").ApproveAsync(2027, 6, version)).Value;
        await ann.PostAsync(2027, 6, approved.Version);

        var told = new Events();
        await AnswerAsync(context, PayrollEvents.EntryPosted, new EntryPosted(Doc(1, source: "erp-sales"), "HQ", "JV-1", new DateOnly(2027, 6, 30)), told); // another module's
        await AnswerAsync(context, PayrollEvents.EntryPosted, new EntryPosted(Doc(7), "HQ", "JV-1", new DateOnly(2027, 6, 30)), told);                    // an answer to another send
        (await ann.GetAsync(2027, 6)).Value.LedgerStatus.ShouldBe("pending");
        told.Published.ShouldBeEmpty();

        await AnswerAsync(context, PayrollEvents.EntryPosted, new EntryPosted(Doc(1), "HQ", "JV-2027-000123", new DateOnly(2027, 6, 30)), told);
        var run = (await ann.GetAsync(2027, 6)).Value;
        var (postedType, postedData) = told.Published.ShouldHaveSingleItem();
        postedType.ShouldBe("erp-payroll.run-posted.v1");
        var posted2 = postedData.ShouldBeOfType<RunPosted>();
        (posted2.CompanyCode, posted2.Year, posted2.Month, posted2.Currency, posted2.EntryNumber, posted2.Version).ShouldBe(("HQ", 2027, 6, "EGP", "JV-2027-000123", 1));
        posted2.Departments.Select(d => (d.UnitId, d.Path, d.Headcount)).ShouldBe([(null, null, 1), (PressUnit, "/hq/press", 1)]); // E-004 has no department
        posted2.Departments.Sum(d => d.NetPay).ShouldBe(run.NetPay);
        posted2.Departments.Sum(d => d.Gross).ShouldBe(run.Gross);
        posted2.Departments.Sum(d => d.EmployerInsurance).ShouldBe(run.EmployerInsurance);
        (run.Status, run.LedgerStatus, run.LedgerEntry).ShouldBe(("posted", "posted", "JV-2027-000123"));
        (await ann.PostAsync(2027, 6, run.Version)).Status.ShouldBe(ResultStatus.Conflict); // already posted
        (await ann.DeleteAsync(2027, 6)).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ARefusalLeavesTheRunApprovedWithTheReasonAndItCanBeSentAgain()
    {
        var (context, version) = await ReadyAsync("p3");
        await using var _ = context;
        var ann = new Fixture(context, "ann");
        var approved = (await new Fixture(context, "bob").ApproveAsync(2027, 6, version)).Value;
        await ann.PostAsync(2027, 6, approved.Version);

        await AnswerAsync(context, PayrollEvents.PostingRejected, new PostingRejected(Doc(1), "HQ", "period-closed", "The period 2027-06 is closed."));
        var refused = (await ann.GetAsync(2027, 6)).Value;
        (refused.Status, refused.LedgerStatus, refused.LedgerCode, refused.LedgerReason).ShouldBe(("approved", "rejected", "period-closed", "The period 2027-06 is closed."));

        var again = (await ann.PostAsync(2027, 6, refused.Version)).Value; // the accountant reopened the period
        again.LedgerStatus.ShouldBe("pending");
        ann.Sent.Published.Select(p => ((PostingRequested)p.Data).Document.Version).ShouldBe([1, 2]); // a new attempt is not a repeat of the refused one

        await AnswerAsync(context, PayrollEvents.PostingRejected, new PostingRejected(Doc(1), "HQ", "period-closed", "late answer to the first send"));
        (await ann.GetAsync(2027, 6)).Value.LedgerStatus.ShouldBe("pending"); // the old answer is ignored
        await AnswerAsync(context, PayrollEvents.EntryPosted, new EntryPosted(Doc(2), "HQ", "JV-9", new DateOnly(2027, 6, 30)));
        (await ann.GetAsync(2027, 6)).Value.Status.ShouldBe("posted");
    }

    private static Dictionary<string, string> Unzip(byte[] file)
    {
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(file));
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        });
    }

    [Fact]
    public async Task TheRegisterIsAWorkbookWithRegisterInsuranceAndTaxSheets()
    {
        await SeedAsync("u3b");
        await using var context = database.For("u3b");
        var f = new Fixture(context);
        await HearAsync(context, June("E-001", 0, 1));
        await f.OpenAsync(2027, 6);

        (await f.ExportAsync(2027, 6)).Status.ShouldBe(ResultStatus.Conflict); // nothing calculated yet
        await f.CalculateAsync(2027, 6, 0);
        var file = (await f.ExportAsync(2027, 6)).Value;
        var arabic = (await f.ExportAsync(2027, 6, arabic: true)).Value;

        file.FileName.ShouldBe("payroll-HQ-2027-06.xlsx");
        var parts = Unzip(file.Content);
        parts["xl/workbook.xml"].ShouldContain("name=\"Register\"");
        parts["xl/workbook.xml"].ShouldContain("name=\"Insurance\"");
        parts["xl/workbook.xml"].ShouldContain("name=\"Income tax\"");
        var register = parts["xl/worksheets/sheet1.xml"];
        register.ShouldContain("Calculated, not approved");
        register.ShouldContain("Basic (BASIC)");
        register.ShouldContain("<v>7200"); // E-001's gross, a number
        register.ShouldContain("No pay is set"); // E-004's warning
        parts["xl/worksheets/sheet2.xml"].ShouldContain("<v>660"); // employee insurance
        parts["xl/worksheets/sheet3.xml"].ShouldContain("<v>168.5");
        Unzip(arabic.Content)["xl/worksheets/sheet1.xml"].ShouldContain("كشف الرواتب");
        Unzip(arabic.Content)["xl/workbook.xml"].ShouldContain("الكشف");
        (await f.ExportAsync(2027, 9)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task APayslipKeepsItsLinesAndWhatItWasBasedOn()
    {
        await SeedAsync("u4");
        await using var context = database.For("u4");
        var f = new Fixture(context);
        await HearAsync(context, June("E-001", 0, 4));
        await f.OpenAsync(2027, 6);
        await f.CalculateAsync(2027, 6, 0);

        var slip = (await f.PayslipAsync(2027, 6, "e-001")).Value;

        slip.Lines.Select(l => (l.Code, l.Kind, l.Amount)).ShouldBe([("BASIC", "earning", 6000m), ("HOUSING", "earning", 1200m), ("LOAN", "deduction", 300m)]);
        (slip.AttendanceRevision, slip.PayFrom, slip.StructureCode, slip.Currency, slip.RunStatus).ShouldBe((4, new DateOnly(2027, 1, 1), "STAFF", "EGP", "calculated"));
        (slip.Gross, slip.Insurable, slip.EmployeeInsurance, slip.IncomeTax, slip.NetPay).ShouldBe((7200m, 6000m, 660m, 168.50m, 7200m - 300m - 660m - 168.50m));
        (await f.PayslipAsync(2027, 6, "E-002")).Status.ShouldBe(ResultStatus.NotFound);
        (await f.PayslipAsync(2027, 5, "E-001")).Status.ShouldBe(ResultStatus.NotFound);
    }

    private async Task<(PayrollDbContext Context, int Version)> ReadyAsync(string tenant)
    {
        await SeedAsync(tenant);
        var context = database.For(tenant);
        var f = new Fixture(context);
        await HearAsync(context, June("E-001", 0, 1));
        context.Add(EmployeePay.Create("HQ", "E-004", new DateOnly(2027, 1, 1), "staff", [new("basic", 3000)]));
        await context.SaveChangesAsync(Ct);
        await HearAsync(context, June("E-004", 0, 1));
        await f.OpenAsync(2027, 6);
        return (context, (await f.CalculateAsync(2027, 6, 0)).Value.Version);
    }

    [Fact]
    public async Task ApprovalChecksTheVersionTheCalculatorAndLocks()
    {
        var (context, version) = await ReadyAsync("u6");
        await using var _ = context;
        var ann = new Fixture(context, "ann");
        var bob = new Fixture(context, "bob");

        await Should.ThrowAsync<DomainException>(async () => await ann.ApproveAsync(2027, 6, version)); // four eyes
        (await bob.ApproveAsync(2027, 6, 99)).Status.ShouldBe(ResultStatus.Conflict); // stale
        var approved = await bob.ApproveAsync(2027, 6, version);

        (approved.Value.Status, approved.Value.ApprovedBy, approved.Value.Version).ShouldBe(("approved", "bob", version + 1));
        approved.Value.NetPay.ShouldBe(approved.Value.Payslips.Sum(p => p.NetPay));
        (await ann.CalculateAsync(2027, 6, version + 1)).Status.ShouldBe(ResultStatus.Conflict);
        (await bob.ApproveAsync(2027, 6, version + 1)).Status.ShouldBe(ResultStatus.Conflict);
        (await ann.DeleteAsync(2027, 6)).Status.ShouldBe(ResultStatus.Conflict);
        (await ann.GetAsync(2027, 6)).Value.Status.ShouldBe("approved");
    }

    [Fact]
    public async Task ApprovalRefusesWhenAttendanceChangedAfterTheCalculation()
    {
        var (context, version) = await ReadyAsync("u7");
        await using var _ = context;
        await HearAsync(context, June("E-001", 4, 2)); // HR closed the month again

        var refused = await new Fixture(context, "bob").ApproveAsync(2027, 6, version);

        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.Errors.Single().ShouldContain("E-001");
        var fresh = await new Fixture(context, "ann").CalculateAsync(2027, 6, version);
        (await new Fixture(context, "bob").ApproveAsync(2027, 6, fresh.Value.Version)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ApprovalRefusesWhenPayChangedAfterTheCalculation()
    {
        var (context, version) = await ReadyAsync("u8");
        await using var _ = context;
        var pay = context.Pay.Single(p => p.EmployeeNumber == "E-001");
        pay.Update("staff", [new("basic", 7000), new("loan", 300)]);
        await context.SaveChangesAsync(Ct);

        var refused = await new Fixture(context, "bob").ApproveAsync(2027, 6, version);

        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.Errors.Single().ShouldContain("E-001");
    }

    [Fact]
    public async Task ARunThatIsNotApprovedCanBeDiscardedAndOpenedAgain()
    {
        var (context, _) = await ReadyAsync("u9");
        await using var __ = context;
        var f = new Fixture(context);

        (await f.DeleteAsync(2027, 6)).IsSuccess.ShouldBeTrue();
        (await f.DeleteAsync(2027, 6)).Status.ShouldBe(ResultStatus.NotFound);
        (await f.OpenAsync(2027, 6)).IsSuccess.ShouldBeTrue();
        context.Set<PayrollRun>().Count().ShouldBe(1);
    }

    [Fact]
    public async Task ARunKeepsTheSettingsItWasCalculatedWithAndWithoutAttendanceTheCompanyCanOptOut()
    {
        await SeedAsync("u10");
        await using var context = database.For("u10");
        var f = new Fixture(context);
        (await f.SettingsAsync()).Value.Version.ShouldBeNull(); // the defaults, not saved yet
        await f.OpenAsync(2027, 6);
        var first = (await f.CalculateAsync(2027, 6, 0)).Value;
        first.Payslips.Single(p => p.EmployeeNumber == "E-001").Warning.ShouldContain("attendance");

        var saved = await f.SaveSettingsAsync(null, days: 31, overtime: 2m, requireAttendance: false);
        var second = (await f.CalculateAsync(2027, 6, first.Version)).Value;

        (saved.Value.Version, saved.Value.DaysInMonth).ShouldBe((0, 31));
        (second.DaysInMonth, second.OvertimeMultiplier, second.RequireAttendance).ShouldBe((31, 2m, false));
        second.Payslips.Single(p => p.EmployeeNumber == "E-001").Warning.ShouldBeNull();
    }

    [Fact]
    public async Task SettingsAreChangedWithTheVersionAndCheckedAndPerTenant()
    {
        await SeedAsync("u11");
        await SeedAsync("u12");
        await using var context = database.For("u11");
        var f = new Fixture(context);

        (await f.SaveSettingsAsync(3)).Status.ShouldBe(ResultStatus.Conflict); // none saved yet
        await f.SaveSettingsAsync(null);
        (await f.SaveSettingsAsync(null)).Status.ShouldBe(ResultStatus.Conflict);
        (await f.SaveSettingsAsync(7)).Status.ShouldBe(ResultStatus.Conflict);
        await Should.ThrowAsync<DomainException>(async () => await f.SaveSettingsAsync(0, days: 20));
        (await f.SaveSettingsAsync(0, days: 28)).Value.Version.ShouldBe(1);
        await using var other = database.For("u12");
        (await new Fixture(other).SettingsAsync()).Value.Version.ShouldBeNull();
    }
}
