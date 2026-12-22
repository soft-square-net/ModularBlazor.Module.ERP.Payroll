using ModularBlazor.Module.ERP.Payroll.Admin.Pages;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

public sealed class SetupPageTests : PayrollTestContext
{
    private IRenderedComponent<Setup> Open()
    {
        var page = Render<Setup>();
        page.WaitForAssertion(() => page.Find("#pr-components tr[data-code='BASIC']"));
        page.WaitForAssertion(() => page.Find("#pr-structures tr[data-code='STAFF']"));
        return page;
    }

    [Fact]
    public void ListsComponentsWithHowEachIsCalculatedAndStructuresWithTheirLines()
    {
        var page = Open();

        page.Find("tr[data-code='HOUSING']").TextContent.ShouldContain("20% of BASIC");
        page.Find("tr[data-code='TRANSPORT']").TextContent.ShouldContain("MIN(BASIC * 0.05, 300)");
        page.Find("tr[data-code='LOAN']").TextContent.ShouldContain("Deduction");
        page.Find("tr[data-code='LOAN']").TextContent.ShouldContain("Inactive");
        page.Find("#pr-structures tr[data-code='STAFF']").TextContent.ShouldContain("BASIC, HOUSING, LOAN");
        page.FindAll("#pr-c-form").Count.ShouldBe(0);
    }

    [Fact]
    public void TheSettingsAreShownAndSavedAsTheyAre()
    {
        var page = Open();

        page.WaitForAssertion(() => page.Find("#pr-st-form"));
        page.Find("#pr-st-days").GetAttribute("value").ShouldBe("30");
        page.Find("#pr-st-days").Change("31");
        page.Find("#pr-st-overtime").Change("2");
        page.Find("#pr-st-second").Change(false);
        page.Find("#pr-st-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/setup/HQ/settings")));
        var body = Api.BodyOf["/api/erp-payroll/setup/HQ/settings"];
        body.ShouldContain("\"daysInMonth\":31");
        body.ShouldContain("\"overtimeMultiplier\":2");
        body.ShouldContain("\"requireSecondApprover\":false");
        body.ShouldContain("\"requireAttendance\":true");
    }

    [Fact]
    public void ListsInArabicWithArabicNamesAndWords()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("tr[data-code='BASIC']").TextContent.ShouldContain("الأجر الأساسي");
            page.Find("tr[data-code='LOAN']").TextContent.ShouldContain("استقطاع");
            page.Find("tr[data-code='HOUSING']").TextContent.ShouldContain("20٪ من BASIC");
        });
    }

    [Fact]
    public void AComponentIsChangedWithItsVersion()
    {
        var page = Open();

        page.Find("tr[data-code='BASIC'] .pr-c-edit").Click();
        page.Find("#pr-c-en").Change("Basic pay");
        page.Find("#pr-c-insurable").Change(false);
        page.Find("#pr-c-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/setup/HQ/components/BASIC")));
        var body = Api.BodyOf["/api/erp-payroll/setup/HQ/components/BASIC"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"nameEn\":\"Basic pay\"");
        body.ShouldContain("\"isInsurable\":false");
        body.ShouldContain("\"isActive\":true");
        page.WaitForAssertion(() => page.FindAll("#pr-c-form").Count.ShouldBe(0));
    }

    [Fact]
    public void ANewPercentComponentSendsItsBaseAndPercentAndNoFormula()
    {
        var page = Open();

        page.Find("#pr-c-new").Click();
        page.Find("#pr-c-code").Change("meal");
        page.Find("#pr-c-en").Change("Meal");
        page.Find("#pr-c-calc").Change("percent");
        page.Find("#pr-c-base").Change("BASIC");
        page.Find("#pr-c-percent").Change("7.5");
        page.Find("#pr-c-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-payroll/setup/HQ/components")));
        var body = Api.BodyOf["/api/erp-payroll/setup/HQ/components"];
        body.ShouldContain("\"code\":\"meal\"");
        body.ShouldContain("\"calculation\":\"percent\"");
        body.ShouldContain("\"baseComponent\":\"BASIC\"");
        body.ShouldContain("\"percent\":7.5");
        body.ShouldNotContain("\"formula\":\"");
    }

    [Fact]
    public void ADeductionIsNeverSentAsTaxableOrInsurable()
    {
        var page = Open();

        page.Find("#pr-c-new").Click();
        page.Find("#pr-c-code").Change("fine");
        page.Find("#pr-c-kind").Change("deduction");
        page.FindAll("#pr-c-taxable").Count.ShouldBe(0);
        page.Find("#pr-c-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-payroll/setup/HQ/components")));
        var body = Api.BodyOf["/api/erp-payroll/setup/HQ/components"];
        body.ShouldContain("\"isTaxable\":false");
        body.ShouldContain("\"isInsurable\":false");
    }

    [Fact]
    public void AStructureIsChangedWithItsVersionAndOnlyFixedLinesCarryDefaults()
    {
        var page = Open();

        page.Find("tr[data-code='STAFF'] .pr-s-edit").Click();
        page.FindAll(".pr-s-line").Count.ShouldBe(3);
        page.FindAll(".pr-s-line-default").Count.ShouldBe(2); // BASIC and LOAN are fixed; HOUSING is calculated
        page.Find(".pr-s-line-default").Change("4500");
        page.FindAll(".pr-s-line-remove")[2].Click();
        page.Find("#pr-s-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/setup/HQ/structures/STAFF")));
        var body = Api.BodyOf["/api/erp-payroll/setup/HQ/structures/STAFF"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"componentCode\":\"BASIC\",\"defaultAmount\":4500");
        body.ShouldContain("\"componentCode\":\"HOUSING\"");
        body.ShouldNotContain("LOAN");
    }
}
