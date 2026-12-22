using ModularBlazor.Module.ERP.Payroll.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

public sealed class RunsPageTests : PayrollTestContext
{
    private IRenderedComponent<Runs> Open(string month = "2027-06")
    {
        var page = Render<Runs>();
        page.WaitForAssertion(() => page.Find("#pr-runs tr[data-month='2027-06']"));
        page.Find($"#pr-runs tr[data-month='{month}'] .pr-run-open").Click();
        page.WaitForAssertion(() => page.Find("#pr-run-card"));
        return page;
    }

    [Fact]
    public void ListsTheRunsAndShowsTheOneOpenedWithItsTotalsAndWarnings()
    {
        var page = Open();

        page.Find("#pr-runs tr[data-month='2027-06']").TextContent.ShouldContain("Calculated");
        page.Find("#pr-run-status").TextContent.ShouldBe("Calculated");
        page.Find("#pr-run-calculated").TextContent.ShouldContain("2027-07-03");
        page.Find("#pr-run-calculated").TextContent.ShouldContain("ann");
        page.Find("#pr-run-totals").TextContent.ShouldContain("9,071.50");
        page.Find("#pr-run-warnings").TextContent.ShouldContain("warnings");
        page.Find("#pr-run-approve").HasAttribute("disabled").ShouldBeTrue(); // a warning blocks it
        page.Find("#pr-run-calculate").TextContent.ShouldBe("Calculate again");
    }

    [Fact]
    public void CalculatingSendsTheRunsVersion()
    {
        var page = Open();

        page.Find("#pr-run-calculate").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-payroll/runs/HQ/2027/6/calculate")));
        Api.BodyOf["/api/erp-payroll/runs/HQ/2027/6/calculate"].ShouldContain("\"version\":1");
    }

    [Fact]
    public void ARunWithoutWarningsCanBeApprovedAndThenHasNoActions()
    {
        Api.Answers["/api/erp-payroll/runs/HQ/2027/6"] = Api.Answers["/api/erp-payroll/runs/HQ/2027/6"].Replace("\"hasWarnings\": true", "\"hasWarnings\": false");
        var page = Open();
        page.FindAll("#pr-run-warnings").Count.ShouldBe(0);
        page.Find("#pr-run-approve").HasAttribute("disabled").ShouldBeFalse();

        page.Find("#pr-run-approve").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-payroll/runs/HQ/2027/6/approve")));
        page.WaitForAssertion(() => page.Find("#pr-run-approved"));
        page.Find("#pr-run-approved").TextContent.ShouldContain("bob");
        page.Find("#pr-run-status").TextContent.ShouldBe("Approved");
        page.FindAll("#pr-run-calculate, #pr-run-approve, #pr-run-delete").Count.ShouldBe(0); // locked
    }

    [Fact]
    public void ARunNotApprovedCanBeDiscarded()
    {
        var page = Open();

        page.Find("#pr-run-delete").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-payroll/runs/HQ/2027/6")));
        page.WaitForAssertion(() => page.FindAll("#pr-run-card").Count.ShouldBe(0));
    }

    [Fact]
    public void AMonthIsStartedWithItsYearAndMonth()
    {
        var page = Render<Runs>();
        page.WaitForAssertion(() => page.Find("#pr-runs"));

        page.Find("#pr-run-year").Change("2027");
        page.Find("#pr-run-month").Change("7");
        page.Find("#pr-run-new-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-payroll/runs/HQ/2027/7")));
        page.WaitForAssertion(() => page.Find("#pr-run-status").TextContent.ShouldBe("Draft"));
        page.FindAll("#pr-run-approve").Count.ShouldBe(0); // nothing calculated yet
    }

    [Fact]
    public void APayslipShowsItsLinesTheDaysAndTheNetPay()
    {
        var page = Open();
        page.WaitForAssertion(() => page.FindComponent<MudTailDataTable>());

        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("E-001"));

        page.WaitForAssertion(() => page.Find("#pr-slip-lines"));
        page.Find("#pr-slip-lines caption").TextContent.ShouldContain("27 days paid of 30 employed; 3 unpaid days; 10 overtime hours");
        page.Find("#pr-slip-lines tr[data-code='BASIC']").TextContent.ShouldContain("5,400.00");
        page.Find("#pr-slip-lines tr[data-code='LOAN']").TextContent.ShouldContain("Deduction");
        page.Find("#pr-slip-net").TextContent.ShouldContain("4,416.00");
    }

    [Fact]
    public void TheRegisterCanBeExportedAndDownloaded()
    {
        var page = Open();

        page.Find(".pr-export-button").Click();

        page.WaitForAssertion(() => page.Find("a.pr-download"));
        Api.Calls.ShouldContain(("GET", "/api/erp-payroll/runs/HQ/2027/6/export"));
        page.Find("a.pr-download").GetAttribute("download").ShouldBe("payroll-HQ-2027-06.xlsx");
        page.Find("a.pr-download").GetAttribute("href")!.ShouldEndWith("base64,UEsDBA==");
    }

    [Fact]
    public void ShowsTheStatusInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#pr-run-status").TextContent.ShouldBe("محسوبة");
            page.Find("#pr-run-calculate").TextContent.ShouldBe("احسب من جديد");
        });
    }
}
