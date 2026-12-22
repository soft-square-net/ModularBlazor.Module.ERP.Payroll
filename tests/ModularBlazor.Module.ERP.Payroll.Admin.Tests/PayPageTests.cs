using ModularBlazor.Module.ERP.Payroll.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

public sealed class PayPageTests : PayrollTestContext
{
    private IRenderedComponent<Pay> Open()
    {
        var page = Render<Pay>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-payroll/pay/HQ/employees")));
        page.WaitForAssertion(() => page.FindComponent<MudTailDataTable>());
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("E-001"));
        page.WaitForAssertion(() => page.Find("#pr-pay-table"));
        return page;
    }

    [Fact]
    public void AnEmployeeShowsTheirPayHistoryWithTheAmountsSet()
    {
        var page = Open();

        page.Find("#pr-pay-card").TextContent.ShouldContain("E-001 - Mona Adel");
        var rows = page.FindAll("#pr-pay-table tbody tr");
        rows.Count.ShouldBe(2);
        rows[1].TextContent.ShouldContain("BASIC 5000, LOAN 400");
    }

    [Fact]
    public void OnlyPayThatHasNotStartedCanBeDeleted()
    {
        var page = Open();

        page.FindAll("tr[data-from='2020-01-01'] .pr-pay-delete").Count.ShouldBe(0);
        page.Find("tr[data-from='2099-01-01'] .pr-pay-delete").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-payroll/pay/HQ/E-001/2099-01-01")));
    }

    [Fact]
    public void TheMonthShowsEachLineAndTheTotals()
    {
        var page = Open();

        page.Find("tr[data-from='2020-01-01'] .pr-pay-show").Click();

        page.WaitForAssertion(() => page.Find("#pr-breakdown"));
        page.Find("#pr-breakdown caption").TextContent.ShouldContain("2020-01-01");
        page.Find("#pr-breakdown caption").TextContent.ShouldContain("EGP");
        page.Find("#pr-breakdown tr[data-code='HOUSING']").TextContent.ShouldContain("1,000.00");
        page.Find("#pr-b-gross").TextContent.ShouldContain("6,000.00");
        page.Find("#pr-b-insurable").TextContent.ShouldContain("5,000.00");
        page.Find("#pr-b-deductions").TextContent.ShouldContain("400.00");
        page.Find("#pr-b-net").TextContent.ShouldContain("5,600.00");
    }

    [Fact]
    public void ANewRowAsksOnlyForTheFixedComponentsAndSendsTheAmountsTyped()
    {
        var page = Open();

        page.Find("#pr-pay-new").Click();
        page.Find("#pr-pay-from").Change("2027-07-01");
        page.FindAll(".pr-pay-amount").Select(i => i.GetAttribute("data-code")).ShouldBe(["BASIC", "LOAN"]); // HOUSING is calculated
        page.Find(".pr-pay-amount[data-code='BASIC']").GetAttribute("placeholder").ShouldBe("4000"); // the structure's default
        page.Find(".pr-pay-amount[data-code='BASIC']").Change("7000");
        page.Find("#pr-pay-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/pay/HQ/E-001/2027-07-01")));
        var body = Api.BodyOf["/api/erp-payroll/pay/HQ/E-001/2027-07-01"];
        body.ShouldContain("\"structureCode\":\"STAFF\"");
        body.ShouldContain("\"componentCode\":\"BASIC\"");
        body.ShouldContain("\"amount\":7000");
        body.ShouldNotContain("LOAN"); // left empty: not sent
        body.ShouldNotContain("\"version\":0");
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-payroll/pay/HQ/E-001/breakdown")));
    }

    [Fact]
    public void ARowIsEditedWithItsVersionAndItsDateCannotChange()
    {
        var page = Open();

        page.Find("tr[data-from='2020-01-01'] .pr-pay-edit").Click();
        page.Find("#pr-pay-from").HasAttribute("disabled").ShouldBeTrue();
        page.Find(".pr-pay-amount[data-code='BASIC']").GetAttribute("value").ShouldBe("5000");
        page.Find(".pr-pay-amount[data-code='BASIC']").Change("5500");
        page.Find("#pr-pay-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/pay/HQ/E-001/2020-01-01")));
        var body = Api.BodyOf["/api/erp-payroll/pay/HQ/E-001/2020-01-01"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"amount\":5500");
        body.ShouldContain("\"amount\":400");
    }

    [Fact]
    public void ShowsTheNamesInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#pr-pay-card").TextContent.ShouldContain("منى عادل");
            page.Find("#pr-pay-new").TextContent.ShouldContain("راتب جديد");
        });
    }
}
