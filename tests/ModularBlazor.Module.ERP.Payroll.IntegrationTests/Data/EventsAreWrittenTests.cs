using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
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

namespace ModularBlazor.Module.ERP.Payroll.IntegrationTests.Data;

/// <summary>
/// With the platform's real integration events: the repositories save on add and update, and the outbox row is written by that save, so a handler must publish BEFORE it saves.
/// A handler that publishes after its save leaves the event unwritten (nothing saves again), and Finance never hears of it. The other tests use a recording fake and cannot see this.
/// </summary>
public sealed class EventsAreWrittenTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 7, 10, 9, 0, 0, TimeSpan.Zero);
    }

    internal sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    internal sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    internal static EfRepository<T> Repo<T>(PayrollDbContext context) where T : class, IAggregateRoot => new(context);

    internal static async Task<int> ApprovedRunVersionAsync(PayrollDbContext context)
    {
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Mona Adel", "منى عادل", "active", new DateOnly(2020, 1, 1), null, 1));
        context.Add(SalaryComponent.Create("HQ", "basic", new ComponentDetails("Basic", null, ComponentKind.Earning, CalculationKind.Fixed, null, 0, null, true, true)));
        context.Add(SalaryStructure.Create("HQ", "staff", "Staff", null, [new("basic", null)]));
        context.Add(EmployeePay.Create("HQ", "E-001", new DateOnly(2027, 1, 1), "staff", [new("basic", 6000)]));
        context.Add(InsuranceRule.Create("HQ", new DateOnly(2027, 1, 1), 2300, 14500, 11, 18.75m));
        context.Add(TaxRule.Create("HQ", new DateOnly(2027, 1, 1), 20000, [new(40000, 0), new(55000, 10), new(null, 15)]));
        await context.SaveChangesAsync(Ct);
        var attendance = new AttendanceClosed("hq", "E-001", 2027, 6, 21, 0, 0, 0, 0, 1);
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), "erp-hr.attendance-closed.v1", "t", "attendance", DateTimeOffset.UnixEpoch, "test", "erp-hr",
            JsonSerializer.SerializeToElement(attendance, IntegrationEnvelope.JsonOptions));
        await new AttendanceClosedHandler(Repo<AttendanceCopy>(context)).HandleAsync(envelope, Ct);
        await context.SaveChangesAsync(Ct);

        var clock = new Clock();
        var companies = new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies());
        await new OpenRunHandler(Repo<PayrollRun>(context), companies, clock).Handle(new OpenRunCommand("hq", 2027, 6), Ct);
        await context.SaveChangesAsync(Ct);
        var calculated = (await new CalculateRunHandler(Repo<PayrollRun>(context), Repo<EmployeeCopy>(context), Repo<EmployeePay>(context), Repo<SalaryStructure>(context), Repo<SalaryComponent>(context),
            Repo<AttendanceCopy>(context), Repo<InsuranceRule>(context), Repo<TaxRule>(context), Repo<PayrollSettings>(context), new Access("ann"), clock).Handle(new CalculateRunCommand("hq", 2027, 6, 0), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        var approved = (await new ApproveRunHandler(Repo<PayrollRun>(context), Repo<EmployeeCopy>(context), Repo<EmployeePay>(context), Repo<AttendanceCopy>(context), new Access("bob"), clock)
            .Handle(new ApproveRunCommand("hq", 2027, 6, calculated.Version), Ct)).Value;
        await context.SaveChangesAsync(Ct);
        return approved.Version;
    }

    [Fact]
    public async Task PostingARunAndSendingItAgainAfterARefusalWriteTheirRequestsToTheOutbox()
    {
        await using var context = database.For("outbox1");
        var version = await ApprovedRunVersionAsync(context);
        var events = new IntegrationEvents<PayrollDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<PayrollDbContext>(new IntegrationEventsOptions { Source = "erp-payroll" }));
        var post = new PostRunHandler(Repo<PayrollRun>(context), events);

        var first = (await post.Handle(new PostRunCommand("hq", 2027, 6, version), Ct)).Value;
        context.ChangeTracker.Clear(); // what the handler saved, and nothing more: no SaveChanges of the test's own
        (await context.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct)).ShouldBe([PayrollEvents.PostingRequested]);

        var refusal = new IntegrationEnvelope(Guid.NewGuid(), PayrollEvents.PostingRejected, "t", "payroll-run", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            JsonSerializer.SerializeToElement(new PostingRejected(new DocumentRef("erp-payroll", "payroll-run", "HQ-2027-06", 1), "HQ", "period-closed", "closed"), IntegrationEnvelope.JsonOptions));
        await new PostingRejectedHandler(Repo<PayrollRun>(context)).HandleAsync(refusal, Ct);
        await context.SaveChangesAsync(Ct);
        var refused = (await new GetRunHandler(Repo<PayrollRun>(context)).Handle(new GetRunQuery("hq", 2027, 6), Ct)).Value;
        refused.LedgerStatus.ShouldBe("rejected");

        await new PostRunHandler(Repo<PayrollRun>(context), events).Handle(new PostRunCommand("hq", 2027, 6, refused.Version), Ct);
        context.ChangeTracker.Clear();
        (await context.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct)).ShouldBe([PayrollEvents.PostingRequested, PayrollEvents.PostingRequested]);
        first.LedgerStatus.ShouldBe("pending");
    }
}
