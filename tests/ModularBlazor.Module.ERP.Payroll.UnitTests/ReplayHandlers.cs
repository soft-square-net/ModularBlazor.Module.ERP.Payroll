using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Payroll.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.RunAggregate;
using ModularBlazor.Module.ERP.Payroll.UseCases;
using ModularBlazor.Module.ERP.Payroll.UseCases.Companies;
using ModularBlazor.Module.ERP.Payroll.UseCases.Runs;

namespace ModularBlazor.Module.ERP.Payroll.UnitTests;

public sealed class ReplayHandlers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly IRepository<PayrollRun> _runs = Substitute.For<IRepository<PayrollRun>>();
    private readonly IRepository<CompanyCopy> _copies = Substitute.For<IRepository<CompanyCopy>>();
    private readonly ICompanyLookup _masterData = Substitute.For<ICompanyLookup>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();

    private ReplayHandler Handler() => new(_runs, new CompanyDirectory(_copies, _masterData), _events);

    private List<(string Type, string Subject)> Published() =>
        [.. _events.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(IIntegrationEvents.Publish)).Select(c => ((string)c.GetArguments()[0]!, (string)c.GetArguments()[2]!))];

    private static List<PayrollRun> Runs(int count, int firstMonth = 1) =>
        [.. Enumerable.Range(0, count).Select(i => PayrollRun.Open("HQ", 2026 + (firstMonth - 1 + i) / 12, (firstMonth - 1 + i) % 12 + 1, "EGP"))];

    [Fact]
    public async Task SendsEachRunOfAPageAndSavesAfterEachPage()
    {
        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        _runs.ListAsync(Arg.Any<PostedRunsOfCompanySpec>(), Arg.Any<CancellationToken>()).Returns(Runs(ReplayHandler.PageSize), Runs(1, 1));

        var result = await Handler().Handle(new ReplayCommand("hq"), Ct);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.Company, result.Value.Sent.Single().Event, result.Value.Sent.Single().Count).ShouldBe(("HQ", PayrollEvents.RunPosted, ReplayHandler.PageSize + 1));
        Published().Count.ShouldBe(ReplayHandler.PageSize + 1);
        Published().ShouldAllBe(p => p.Type == PayrollEvents.RunPosted && p.Subject.StartsWith("payroll-run-posted:HQ-"));
        await _runs.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>()); // a full page, then a short one
    }

    [Fact]
    public async Task SendsNothingForACompanyWithNoBookedRunAndNothingForAnUnknownCompany()
    {
        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        _runs.ListAsync(Arg.Any<PostedRunsOfCompanySpec>(), Arg.Any<CancellationToken>()).Returns([]);
        (await Handler().Handle(new ReplayCommand("HQ"), Ct)).Value.Sent.Single().Count.ShouldBe(0);

        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns((CompanyCopy?)null);
        (await Handler().Handle(new ReplayCommand("ZZ"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        Published().ShouldBeEmpty();
    }

    [Fact]
    public void ReplayIsItsOwnPermissionAndIsBlockedWhileActing()
    {
        PayrollPermissions.All.Single(p => p.Name == PayrollPermissions.Replay).BlockedWhileActing.ShouldBeTrue();
        PayrollPermissions.Replay.ShouldBe("erp-payroll.replay");
        new[] { PayrollPermissions.RunRead, PayrollPermissions.RunPost, PayrollPermissions.RunApprove }.ShouldNotContain(PayrollPermissions.Replay);
    }
}
