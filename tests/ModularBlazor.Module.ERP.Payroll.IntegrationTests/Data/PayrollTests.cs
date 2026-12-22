using System.Text.Json;
using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;
using ModularBlazor.Module.ERP.Payroll.Infrastructure.Data;
using ModularBlazor.Module.ERP.Payroll.UseCases;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Employees;
using ModularBlazor.Module.ERP.Payroll.UseCases.Pay;
using ModularBlazor.Module.ERP.Payroll.UseCases.Rules;
using ModularBlazor.Module.ERP.Payroll.UseCases.Setup;

namespace ModularBlazor.Module.ERP.Payroll.IntegrationTests.Data;

/// <summary>Payroll setup and pay in a real database: copies from HR's events, components, structures and each employee's dated pay.</summary>
public sealed class PayrollTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Fixture(PayrollDbContext context)
    {
        private readonly EfRepository<SalaryComponent> _components = new(context);
        private readonly EfRepository<SalaryStructure> _structures = new(context);
        private readonly EfRepository<EmployeeCopy> _employees = new(context);
        private readonly EfRepository<EmployeePay> _pay = new(context);
        private readonly TimeProvider _clock = new Clock(new DateTimeOffset(2027, 6, 15, 9, 0, 0, TimeSpan.Zero));
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<ComponentDto>> CreateComponentAsync(string code, ComponentInput input) =>
            SaveAsync(new CreateComponentHandler(_components, Companies).Handle(new CreateComponentCommand("hq", code, input), Ct));
        public Task<Result<ComponentDto>> UpdateComponentAsync(string code, int version, ComponentInput input, bool active = true) =>
            SaveAsync(new UpdateComponentHandler(_components, _structures).Handle(new UpdateComponentCommand("hq", code, version, input, active), Ct));
        public Task<Result<IReadOnlyList<ComponentDto>>> ComponentsAsync() => new ListComponentsHandler(_components, Companies).Handle(new ListComponentsQuery("hq"), Ct).AsTask();
        public Task<Result<StructureDto>> CreateStructureAsync(string code, params (string Code, decimal? Default)[] lines) =>
            SaveAsync(new CreateStructureHandler(_structures, _components, Companies).Handle(
                new CreateStructureCommand("hq", code, new StructureInput("Staff", null, [.. lines.Select(l => new StructureLineDto(l.Code, l.Default))])), Ct));
        public Task<Result<StructureDto>> UpdateStructureAsync(string code, int version, bool active, params (string Code, decimal? Default)[] lines) =>
            SaveAsync(new UpdateStructureHandler(_structures, _components).Handle(
                new UpdateStructureCommand("hq", code, version, new StructureInput("Staff", null, [.. lines.Select(l => new StructureLineDto(l.Code, l.Default))]), active), Ct));
        public Task<Result<EmployeePayDto>> SavePayAsync(string employee, string from, int? version, string structure, params (string Code, decimal Amount)[] amounts) =>
            SaveAsync(new SavePayHandler(_employees, _pay, _structures, _components).Handle(
                new SavePayCommand("hq", employee, DateOnly.Parse(from), version, new PayInput(structure, [.. amounts.Select(a => new PayAmountDto(a.Code, a.Amount))])), Ct));
        public Task<Result<IReadOnlyList<EmployeePayDto>>> ListPayAsync(string employee) => new ListPayHandler(_employees, _pay).Handle(new ListPayQuery("hq", employee), Ct).AsTask();
        public Task<Result> DeletePayAsync(string employee, string from) => SaveAsync(new DeletePayHandler(_pay, _clock).Handle(new DeletePayCommand("hq", employee, DateOnly.Parse(from)), Ct));
        public Task<Result<PayBreakdownDto>> BreakdownAsync(string employee, string? on = null) =>
            new GetPayBreakdownHandler(_employees, _pay, _structures, _components, new EfRepository<InsuranceRule>(context), new EfRepository<TaxRule>(context), Companies, _clock).Handle(new GetPayBreakdownQuery("hq", employee, on is null ? null : DateOnly.Parse(on)), Ct).AsTask();
        public Task<Result<InsuranceRuleDto>> SaveInsuranceAsync(string from, int? version, decimal min, decimal max, decimal employee, decimal employer) =>
            SaveAsync(new SaveInsuranceRuleHandler(new EfRepository<InsuranceRule>(context), Companies).Handle(
                new SaveInsuranceRuleCommand("hq", DateOnly.Parse(from), version, new InsuranceRuleInput(min, max, employee, employer)), Ct));
        public Task<Result<IReadOnlyList<InsuranceRuleDto>>> InsuranceAsync() => new ListInsuranceRulesHandler(new EfRepository<InsuranceRule>(context), Companies).Handle(new ListInsuranceRulesQuery("hq"), Ct).AsTask();
        public Task<Result> DeleteInsuranceAsync(string from) =>
            SaveAsync(new DeleteInsuranceRuleHandler(new EfRepository<InsuranceRule>(context), _clock).Handle(new DeleteInsuranceRuleCommand("hq", DateOnly.Parse(from)), Ct));
        public Task<Result<TaxRuleDto>> SaveTaxAsync(string from, int? version, decimal exemption, params (decimal? UpTo, decimal Rate)[] brackets) =>
            SaveAsync(new SaveTaxRuleHandler(new EfRepository<TaxRule>(context), Companies).Handle(
                new SaveTaxRuleCommand("hq", DateOnly.Parse(from), version, new TaxRuleInput(exemption, [.. brackets.Select(b => new TaxBracketDto(b.UpTo, b.Rate))])), Ct));
        public Task<Result<IReadOnlyList<TaxRuleDto>>> TaxAsync() => new ListTaxRulesHandler(new EfRepository<TaxRule>(context), Companies).Handle(new ListTaxRulesQuery("hq"), Ct).AsTask();
        public Task<Result> DeleteTaxAsync(string from) =>
            SaveAsync(new DeleteTaxRuleHandler(new EfRepository<TaxRule>(context), _clock).Handle(new DeleteTaxRuleCommand("hq", DateOnly.Parse(from)), Ct));
        public Task<Result<EmployeePayDto>> SaveUninsuredPayAsync(string employee, string from, params (string Code, decimal Amount)[] amounts) =>
            SaveAsync(new SavePayHandler(_employees, _pay, _structures, _components).Handle(
                new SavePayCommand("hq", employee, DateOnly.Parse(from), null, new PayInput("staff", [.. amounts.Select(a => new PayAmountDto(a.Code, a.Amount))], false)), Ct));
        public ValueTask<IReadOnlyList<PayrollEmployeeDto>> EmployeesAsync(string? search = null) =>
            new ListPayrollEmployeesHandler(_employees).Handle(new ListPayrollEmployeesQuery("hq", search), Ct);
    }

    private static ComponentInput Fixed(string name, bool taxable = true, bool insurable = false, string kind = "earning") =>
        new(name, null, kind, "fixed", null, 0, null, taxable, insurable);

    private static ComponentInput Percent(string of, decimal percent) => new("Percent", null, "earning", "percent", of, percent, null, true, false);

    private static ComponentInput Formula(string formula) => new("Formula", null, "earning", "formula", null, 0, formula, true, false);

    /// <summary>Company HQ (EGP); employees E-001 (hired 2020) and E-002 (hired 2027-03-01, left 2027-12-31) as HR's events would have made them.</summary>
    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        await HearAsync(context, new EmployeeChanged("HQ", "E-001", "Mona Adel", "منى عادل", "active", new DateOnly(2020, 1, 1), null, 1));
        await HearAsync(context, new EmployeeChanged("HQ", "E-002", "Omar Said", "عمر سعيد", "left", new DateOnly(2027, 3, 1), new DateOnly(2027, 12, 31), 4));
        var f = new Fixture(context);
        (await f.CreateComponentAsync("basic", Fixed("Basic", insurable: true))).IsSuccess.ShouldBeTrue();
        (await f.CreateComponentAsync("housing", Percent("basic", 20))).IsSuccess.ShouldBeTrue();
        (await f.CreateComponentAsync("bonus", Fixed("Bonus"))).IsSuccess.ShouldBeTrue();
        (await f.CreateComponentAsync("loan", Fixed("Loan", false, false, "deduction"))).IsSuccess.ShouldBeTrue();
        (await f.CreateStructureAsync("staff", ("basic", null), ("housing", null), ("bonus", 100m), ("loan", null))).IsSuccess.ShouldBeTrue();
    }

    private static async Task HearAsync(PayrollDbContext context, EmployeeChanged e)
    {
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), "erp-hr.employee-changed.v1", "t", "employee", DateTimeOffset.UnixEpoch, "test", "erp-hr",
            JsonSerializer.SerializeToElement(e, IntegrationEnvelope.JsonOptions));
        await new EmployeeChangedHandler(new EfRepository<EmployeeCopy>(context)).HandleAsync(envelope, Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task HRsEventsMakeAndUpdateTheCopiesAndAnOlderOneIsIgnored()
    {
        await SeedAsync("p1");
        await using var context = database.For("p1");

        await HearAsync(context, new EmployeeChanged("hq", "e-001", "Mona A. Adel", "منى", "on-leave", new DateOnly(2020, 1, 1), null, 2));
        await HearAsync(context, new EmployeeChanged("HQ", "E-001", "Stale name", "قديم", "left", new DateOnly(2020, 1, 1), null, 1));
        var contract = new ContractChanged("HQ", "E-001", 1, "permanent", new DateOnly(2020, 1, 1), null, "Editor", "محرر", 5, false, 0);
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), "erp-hr.contract-changed.v1", "t", "contract", DateTimeOffset.UnixEpoch, "test", "erp-hr",
            JsonSerializer.SerializeToElement(contract, IntegrationEnvelope.JsonOptions));
        await new ContractChangedHandler(new EfRepository<ContractCopy>(context)).HandleAsync(envelope, Ct);
        await context.SaveChangesAsync(Ct);

        var listed = await new Fixture(context).EmployeesAsync();
        listed.Select(e => (e.Number, e.NameEn, e.Status)).ShouldBe([("E-001", "Mona A. Adel", "on-leave"), ("E-002", "Omar Said", "left")]);
        (await new Fixture(context).EmployeesAsync("omar")).Select(e => e.Number).ShouldBe(["E-002"]);
        context.Contracts.Single().JobTitleEn.ShouldBe("Editor");
    }

    [Fact]
    public async Task ARowThatIsNotSavedYetSaysSoInsteadOfBlamingSomeoneElse()
    {
        await SeedAsync("p-nv");
        await using var context = database.For("p-nv");
        var f = new Fixture(context);

        var insurance = await f.SaveInsuranceAsync("2027-01-01", 0, 2300m, 14500m, 11m, 18.75m); // a new row is saved without a version
        var tax = await f.SaveTaxAsync("2027-01-01", 0, 0m, (5000m, 10m), (null, 20m));

        insurance.Status.ShouldBe(ResultStatus.Conflict);
        insurance.Errors.Single().ShouldContain("no version");
        tax.Status.ShouldBe(ResultStatus.Conflict);
        tax.Errors.Single().ShouldContain("no version");
    }

    [Fact]
    public async Task ComponentsAreUniquePerCompanyAndChangedWithTheVersion()
    {
        await SeedAsync("p2");
        await using var context = database.For("p2");
        var f = new Fixture(context);

        (await f.CreateComponentAsync("BASIC", Fixed("Again"))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.UpdateComponentAsync("nope", 0, Fixed("x"))).Status.ShouldBe(ResultStatus.NotFound);
        (await f.UpdateComponentAsync("bonus", 5, Fixed("Bonus"))).Status.ShouldBe(ResultStatus.Conflict);
        var updated = await f.UpdateComponentAsync("bonus", 0, Fixed("Bonus pay", taxable: false), active: true);
        await Should.ThrowAsync<DomainException>(async () => await f.CreateComponentAsync("circle", Percent("circle", 5)));

        (updated.Value.NameEn, updated.Value.IsTaxable, updated.Value.Version).ShouldBe(("Bonus pay", false, 1));
        var all = (await f.ComponentsAsync()).Value;
        all.Select(c => c.Code).ShouldBe(["BASIC", "BONUS", "HOUSING", "LOAN"]);
        all.Single(c => c.Code == "HOUSING").ShouldBeEquivalentTo(
            new ComponentDto("HQ", "HOUSING", "Percent", "Percent", "earning", "percent", "BASIC", 20m, null, true, false, true, 0));
    }

    [Fact]
    public async Task AStructureNeedsExistingActiveComponentsThatDoNotCircle()
    {
        await SeedAsync("p3");
        await using var context = database.For("p3");
        var f = new Fixture(context);
        await f.CreateComponentAsync("a", Percent("b", 10));
        await f.CreateComponentAsync("b", Formula("a + 1"));
        await f.CreateComponentAsync("off", Fixed("Off"));
        await f.UpdateComponentAsync("off", 0, Fixed("Off"), active: false);

        (await f.CreateStructureAsync("staff", ("basic", null))).Status.ShouldBe(ResultStatus.Conflict); // exists
        (await f.CreateStructureAsync("ghost", ("nothing", null))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateStructureAsync("noBase", ("housing", null))).Status.ShouldBe(ResultStatus.Invalid); // housing needs basic in the structure
        (await f.CreateStructureAsync("loop", ("a", null), ("b", null))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateStructureAsync("inactive", ("off", null))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateStructureAsync("dflt", ("basic", null), ("housing", 5m))).Status.ShouldBe(ResultStatus.Invalid); // a calculated one has no default
        (await f.CreateStructureAsync("ok", ("housing", null), ("basic", 3000m))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ChangingAComponentThatWouldBreakAStructureIsRefused()
    {
        await SeedAsync("p4");
        await using var context = database.For("p4");
        var f = new Fixture(context);

        // housing as "a percent of bonus" works only if the structure has a bonus: staff has; one without would not
        await f.CreateStructureAsync("lean", ("basic", null), ("housing", null));
        var refused = await f.UpdateComponentAsync("housing", 0, Percent("bonus", 20));
        var fine = await f.UpdateComponentAsync("housing", 0, Percent("basic", 25));

        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.Errors.Single().ShouldContain("lean");
        fine.Value.Percent.ShouldBe(25m);
    }

    [Fact]
    public async Task AStructureIsChangedWithTheVersionAndCanBeDeactivated()
    {
        await SeedAsync("p5");
        await using var context = database.For("p5");
        var f = new Fixture(context);

        (await f.UpdateStructureAsync("staff", 9, true, ("basic", null))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.UpdateStructureAsync("none", 0, true, ("basic", null))).Status.ShouldBe(ResultStatus.NotFound);
        (await f.UpdateStructureAsync("staff", 0, true, ("housing", null))).Status.ShouldBe(ResultStatus.Invalid);
        var updated = await f.UpdateStructureAsync("staff", 0, false, ("basic", 4000m), ("housing", null));

        (updated.Value.Version, updated.Value.IsActive, updated.Value.Lines.Count).ShouldBe((1, false, 2));
    }

    [Fact]
    public async Task PayIsSetByDateAndTheBreakdownUsesTheRowInForce()
    {
        await SeedAsync("p6");
        await using var context = database.For("p6");
        var f = new Fixture(context);

        var first = await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 400m));
        var raise = await f.SavePayAsync("e-001", "2027-07-01", null, "staff", ("basic", 6000m), ("bonus", 250m), ("loan", 400m));
        var before = (await f.BreakdownAsync("e-001", "2027-06-30")).Value;
        var after = (await f.BreakdownAsync("e-001", "2027-07-01")).Value;
        var today = (await f.BreakdownAsync("E-001")).Value; // the clock says 15 June 2027

        first.IsSuccess.ShouldBeTrue();
        (raise.Value.Version, raise.Value.Amounts.Count).ShouldBe((0, 3));
        (before.EffectiveFrom, before.Gross, before.Net, before.Currency).ShouldBe((new DateOnly(2027, 1, 1), 5000m + 1000m + 100m, 6100m - 400m, "EGP")); // bonus defaults to 100
        (after.EffectiveFrom, after.Gross, after.Insurable, after.Deductions).ShouldBe((new DateOnly(2027, 7, 1), 6000m + 1200m + 250m, 6000m, 400m));
        today.EffectiveFrom.ShouldBe(new DateOnly(2027, 1, 1));
        after.Lines.Select(l => (l.Code, l.Amount)).ShouldBe([("BASIC", 6000m), ("HOUSING", 1200m), ("BONUS", 250m), ("LOAN", 400m)]);
        (await f.ListPayAsync("e-001")).Value.Select(p => p.EffectiveFrom).ShouldBe([new DateOnly(2027, 7, 1), new DateOnly(2027, 1, 1)]);
    }

    [Fact]
    public async Task PayIsCheckedAgainstTheEmployeeTheStructureAndTheAmounts()
    {
        await SeedAsync("p7");
        await using var context = database.For("p7");
        var f = new Fixture(context);

        (await f.SavePayAsync("nobody", "2027-01-01", null, "staff", ("basic", 1m), ("loan", 0m))).Status.ShouldBe(ResultStatus.NotFound);
        (await f.SavePayAsync("e-001", "2027-01-01", null, "ghost", ("basic", 1m))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("loan", 1m))).Status.ShouldBe(ResultStatus.Invalid); // basic has no amount
        (await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 1m), ("loan", 1m), ("housing", 5m))).Status.ShouldBe(ResultStatus.Invalid); // housing is calculated
        (await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 1m), ("loan", 1m), ("bogus", 5m))).Status.ShouldBe(ResultStatus.Invalid);
        await Should.ThrowAsync<DomainException>(async () => await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", -5m), ("loan", 1m)));
        (await f.SavePayAsync("e-002", "2027-02-28", null, "staff", ("basic", 1m), ("loan", 0m))).Status.ShouldBe(ResultStatus.Invalid); // before their hire date
        (await f.SavePayAsync("e-002", "2028-01-01", null, "staff", ("basic", 1m), ("loan", 0m))).Status.ShouldBe(ResultStatus.Invalid); // after they left
        (await f.SavePayAsync("e-002", "2027-03-01", null, "staff", ("basic", 1m), ("loan", 0m))).IsSuccess.ShouldBeTrue();
        (await f.ListPayAsync("nobody")).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ARowIsChangedWithItsVersionAndNeverSilentlyReplaced()
    {
        await SeedAsync("p8");
        await using var context = database.For("p8");
        var f = new Fixture(context);
        await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 0m));

        var again = await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 9999m), ("loan", 0m)); // same date, no version
        var stale = await f.SavePayAsync("e-001", "2027-01-01", 4, "staff", ("basic", 9999m), ("loan", 0m));
        var changed = await f.SavePayAsync("e-001", "2027-01-01", 0, "staff", ("basic", 5500m), ("loan", 0m));
        var created = await f.SavePayAsync("e-001", "2028-01-01", 0, "staff", ("basic", 1m), ("loan", 0m)); // a version for a row that does not exist

        again.Status.ShouldBe(ResultStatus.Conflict);
        again.Errors.Single().ShouldContain("already pay from 2027-01-01");
        (stale.Status, created.Status).ShouldBe((ResultStatus.Conflict, ResultStatus.Conflict));
        (changed.Value.Version, changed.Value.Amounts.Single(a => a.ComponentCode == "BASIC").Amount).ShouldBe((1, 5500m));
    }

    [Fact]
    public async Task OnlyPayThatHasNotStartedCanBeDeleted()
    {
        await SeedAsync("p9");
        await using var context = database.For("p9");
        var f = new Fixture(context);
        await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 0m));
        await f.SavePayAsync("e-001", "2027-09-01", null, "staff", ("basic", 6000m), ("loan", 0m));

        (await f.DeletePayAsync("e-001", "2027-01-01")).Status.ShouldBe(ResultStatus.Conflict); // started
        (await f.DeletePayAsync("e-001", "2027-09-01")).IsSuccess.ShouldBeTrue(); // the clock says June
        (await f.DeletePayAsync("e-001", "2027-09-01")).Status.ShouldBe(ResultStatus.NotFound);
        (await f.ListPayAsync("e-001")).Value.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AnInactiveStructureTakesNoNewPayButExistingPayStillCalculates()
    {
        await SeedAsync("p10");
        await using var context = database.For("p10");
        var f = new Fixture(context);
        await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 0m));

        await f.UpdateStructureAsync("staff", 0, false, ("basic", null), ("housing", null), ("bonus", 100m), ("loan", null));

        (await f.SavePayAsync("e-001", "2027-08-01", null, "staff", ("basic", 5000m), ("loan", 0m))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.BreakdownAsync("e-001")).IsSuccess.ShouldBeTrue();
        (await f.BreakdownAsync("e-001", "2019-01-01")).Status.ShouldBe(ResultStatus.NotFound); // no pay yet that day
    }

    [Fact]
    public async Task TenantsAreSeparate()
    {
        await SeedAsync("p11");
        await SeedAsync("p12");
        await using (var context = database.For("p11"))
            await new Fixture(context).SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 0m));
        await using var other = database.For("p12");

        (await new Fixture(other).ListPayAsync("e-001")).Value.ShouldBeEmpty();
        (await new Fixture(other).ComponentsAsync()).Value.Count.ShouldBe(4);
    }

    private static (decimal?, decimal)[] Egypt() => [(40000m, 0m), (55000m, 10m), (null, 15m)];

    [Fact]
    public async Task WithoutRulesTheBreakdownLeavesInsuranceAndTaxEmpty()
    {
        await SeedAsync("r1");
        await using var context = database.For("r1");
        var f = new Fixture(context);
        await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 400m));

        var b = (await f.BreakdownAsync("e-001", "2027-02-01")).Value;

        (b.EmployeeInsurance, b.EmployerInsurance, b.IncomeTax, b.NetPay, b.InsuranceRuleFrom, b.TaxRuleFrom).ShouldBe((null, null, null, null, null, null));
        b.Net.ShouldBe(5700m);
    }

    [Fact]
    public async Task TheBreakdownTakesInsuranceAndTaxFromTheRulesInForceThatDay()
    {
        await SeedAsync("r2");
        await using var context = database.For("r2");
        var f = new Fixture(context);
        await f.SavePayAsync("e-001", "2027-01-01", null, "staff", ("basic", 5000m), ("loan", 400m));
        (await f.SaveInsuranceAsync("2027-01-01", null, 2300m, 14500m, 11m, 18.75m)).IsSuccess.ShouldBeTrue();
        (await f.SaveInsuranceAsync("2027-07-01", null, 2300m, 14500m, 12m, 18.75m)).IsSuccess.ShouldBeTrue();
        (await f.SaveTaxAsync("2027-01-01", null, 20000m, Egypt())).IsSuccess.ShouldBeTrue();

        var june = (await f.BreakdownAsync("e-001", "2027-06-30")).Value;
        var july = (await f.BreakdownAsync("e-001", "2027-07-01")).Value;

        // taxable 6100 (basic 5000 + housing 1000 + bonus 100), insurable 5000, loan 400
        (june.InsuranceWage, june.EmployeeInsurance, june.EmployerInsurance).ShouldBe((5000m, 550m, 937.50m));
        june.IncomeTax.ShouldBe(55m); // (6100 - 550) * 12 - 20000 = 46600; 6600 * 10% / 12
        june.NetPay.ShouldBe(5700m - 550m - 55m);
        (june.InsuranceRuleFrom, june.TaxRuleFrom).ShouldBe((new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1)));
        (july.EmployeeInsurance, july.InsuranceRuleFrom).ShouldBe((600m, new DateOnly(2027, 7, 1)));
        july.IncomeTax.ShouldBe(50m); // (6100 - 600) * 12 - 20000 = 46000; 6000 * 10% / 12
    }

    [Fact]
    public async Task AnUninsuredEmployeePaysNoInsuranceEvenWithoutAnInsuranceRule()
    {
        await SeedAsync("r3");
        await using var context = database.For("r3");
        var f = new Fixture(context);
        (await f.SaveUninsuredPayAsync("e-001", "2027-01-01", ("basic", 5000m), ("loan", 0m))).Value.IsInsured.ShouldBeFalse();
        await f.SaveTaxAsync("2027-01-01", null, 20000m, Egypt());

        var b = (await f.BreakdownAsync("e-001", "2027-02-01")).Value;

        (b.IsInsured, b.EmployeeInsurance, b.InsuranceWage, b.InsuranceRuleFrom).ShouldBe((false, 0m, 0m, null));
        b.IncomeTax.ShouldBe(110m); // 6100 * 12 - 20000 = 53200; (53200 - 40000) * 10% / 12
    }

    [Fact]
    public async Task InsuranceRowsAreAddedChangedWithTheVersionAndDeletedOnlyBeforeTheyStart()
    {
        await SeedAsync("r4");
        await using var context = database.For("r4");
        var f = new Fixture(context);

        var first = await f.SaveInsuranceAsync("2027-01-01", null, 2300m, 14500m, 11m, 18.75m);
        var duplicate = await f.SaveInsuranceAsync("2027-01-01", null, 2300m, 14500m, 11m, 18.75m);
        var stale = await f.SaveInsuranceAsync("2027-01-01", 7, 2300m, 14500m, 11m, 18.75m);
        var missing = await f.SaveInsuranceAsync("2028-01-01", 0, 2300m, 14500m, 11m, 18.75m);
        var changed = await f.SaveInsuranceAsync("2027-01-01", 0, 2400m, 15000m, 11m, 18.75m);
        await Should.ThrowAsync<DomainException>(async () => await f.SaveInsuranceAsync("2029-01-01", null, 5000m, 100m, 11m, 18m));
        await f.SaveInsuranceAsync("2099-01-01", null, 2500m, 16000m, 11m, 18.75m);

        first.IsSuccess.ShouldBeTrue();
        (duplicate.Status, stale.Status, missing.Status).ShouldBe((ResultStatus.Conflict, ResultStatus.Conflict, ResultStatus.Conflict));
        (changed.Value.Version, changed.Value.MaxWage).ShouldBe((1, 15000m));
        (await f.InsuranceAsync()).Value.Select(r => r.EffectiveFrom).ShouldBe([new DateOnly(2099, 1, 1), new DateOnly(2027, 1, 1)]);
        (await f.DeleteInsuranceAsync("2027-01-01")).Status.ShouldBe(ResultStatus.Conflict); // started (the clock says June 2027)
        (await f.DeleteInsuranceAsync("2099-01-01")).IsSuccess.ShouldBeTrue();
        (await f.DeleteInsuranceAsync("2099-01-01")).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task TaxRowsKeepTheirBracketsInOrderAndFollowTheSameRules()
    {
        await SeedAsync("r5");
        await using var context = database.For("r5");
        var f = new Fixture(context);

        var first = await f.SaveTaxAsync("2027-01-01", null, 20000m, Egypt());
        (await f.SaveTaxAsync("2027-01-01", null, 20000m, Egypt())).Status.ShouldBe(ResultStatus.Conflict);
        var changed = await f.SaveTaxAsync("2027-01-01", 0, 25000m, (30000m, 0m), (null, 12.5m));
        await Should.ThrowAsync<DomainException>(async () => await f.SaveTaxAsync("2028-01-01", null, 0m, (1000m, 0m)));
        await f.SaveTaxAsync("2099-01-01", null, 0m, (null, 10m));

        first.Value.Brackets.Select(b => (b.UpTo, b.Rate)).ShouldBe([(40000m, 0m), (55000m, 10m), ((decimal?)null, 15m)]);
        (changed.Value.Version, changed.Value.Brackets.Count, changed.Value.PersonalExemption).ShouldBe((1, 2, 25000m));
        (await f.TaxAsync()).Value.Select(r => r.EffectiveFrom).ShouldBe([new DateOnly(2099, 1, 1), new DateOnly(2027, 1, 1)]);
        (await f.DeleteTaxAsync("2027-01-01")).Status.ShouldBe(ResultStatus.Conflict);
        (await f.DeleteTaxAsync("2099-01-01")).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task RulesAreSeparatePerTenant()
    {
        await SeedAsync("r6");
        await SeedAsync("r7");
        await using (var context = database.For("r6"))
            await new Fixture(context).SaveInsuranceAsync("2027-01-01", null, 2300m, 14500m, 11m, 18.75m);
        await using var other = database.For("r7");

        (await new Fixture(other).InsuranceAsync()).Value.ShouldBeEmpty();
    }
}
