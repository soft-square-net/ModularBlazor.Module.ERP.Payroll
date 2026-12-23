using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.Infrastructure.Data;
using ModularBlazor.Module.ERP.Payroll.UseCases;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;
using static ModularBlazor.Module.ERP.Payroll.IntegrationTests.Data.EventsAreWrittenTests;

namespace ModularBlazor.Module.ERP.Payroll.IntegrationTests.Data;

/// <summary>
/// With the platform's real integration events: a replay writes the booked runs' totals again, through its own save, and changes no record. Its own database (class fixture), so the
/// outbox rows of the other tests do not mix with these.
/// </summary>
public sealed class ReplayTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReplayWritesTheBookedRunsTotalsAgainAndNothingForARunNotBooked()
    {
        await using var context = database.For("replay1");
        var version = await ApprovedRunVersionAsync(context);
        var events = new IntegrationEvents<PayrollDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<PayrollDbContext>(new IntegrationEventsOptions { Source = "erp-payroll" }));
        await new PostRunHandler(Repo<PayrollRun>(context), events).Handle(new PostRunCommand("hq", 2027, 6, version), Ct);
        context.ChangeTracker.Clear();
        var booked = new IntegrationEnvelope(Guid.NewGuid(), PayrollEvents.EntryPosted, "t", "payroll-run", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            JsonSerializer.SerializeToElement(new EntryPosted(new DocumentRef("erp-payroll", "payroll-run", "HQ-2027-06", 1), "HQ", "JV-2027-000123", new DateOnly(2027, 6, 30)), IntegrationEnvelope.JsonOptions));
        await new EntryPostedHandler(Repo<PayrollRun>(context), events).HandleAsync(booked, Ct);
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();
        // the current month's run is only opened: it has sent no run-posted event and must send none now
        await new OpenRunHandler(Repo<PayrollRun>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), new Clock()).Handle(new OpenRunCommand("hq", 2027, 7), Ct);
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();

        var replay = (await new ReplayHandler(Repo<PayrollRun>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), events).Handle(new ReplayCommand("hq"), Ct)).Value;

        replay.Sent.Select(s => (s.Event, s.Count)).ShouldBe([(PayrollEvents.RunPosted, 1)]);
        context.ChangeTracker.Clear(); // what the handlers saved, and nothing more: no SaveChanges of the test's own
        var rows = await context.Set<OutboxMessage>().Where(m => m.Type == PayrollEvents.RunPosted).ToListAsync(Ct);
        rows.Count.ShouldBe(2); // the booking's own, and the replay's
        var data = rows.Select(r => JsonDocument.Parse(r.Envelope).RootElement.GetProperty("data").GetRawText()).ToList();
        data[1].ShouldBe(data[0]); // identical content and version, so a module that holds the first ignores the second
        var posted = JsonSerializer.Deserialize<RunPosted>(data[1], IntegrationEnvelope.JsonOptions)!;
        (posted.Year, posted.Month, posted.EntryNumber, posted.Version).ShouldBe((2027, 6, "JV-2027-000123", 1));
        (await context.Set<PayrollRun>().CountAsync(Ct)).ShouldBe(2);
    }
}
