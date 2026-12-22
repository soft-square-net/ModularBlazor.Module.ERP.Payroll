using ModularBlazor.Module.ERP.Payroll.Admin.Pages;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

public sealed class RulesPageTests : PayrollTestContext
{
    private IRenderedComponent<Rules> Open()
    {
        var page = Render<Rules>();
        page.WaitForAssertion(() => page.Find("#pr-insurance tr[data-from='2020-01-01']"));
        page.WaitForAssertion(() => page.Find("#pr-tax tr[data-from='2020-01-01']"));
        return page;
    }

    [Fact]
    public void ShowsBothTablesWithTheirFiguresAndTheNoteToCheckThem()
    {
        var page = Open();

        page.Find("#pr-rules-note").TextContent.ShouldContain("accountant");
        var insurance = page.Find("#pr-insurance tr[data-from='2020-01-01']").TextContent;
        insurance.ShouldContain("2,300.00");
        insurance.ShouldContain("14,500.00");
        insurance.ShouldContain("18.75");
        page.Find("#pr-tax tr[data-from='2020-01-01']").TextContent.ShouldContain("Up to 40000: 0%");
        page.Find("#pr-tax tr[data-from='2020-01-01']").TextContent.ShouldContain("Everything above: 15%");
    }

    [Fact]
    public void OnlyRowsThatHaveNotStartedCanBeDeleted()
    {
        var page = Open();

        page.FindAll("#pr-insurance tr[data-from='2020-01-01'] .pr-i-delete").Count.ShouldBe(0);
        page.FindAll("#pr-tax .pr-t-delete").Count.ShouldBe(0);
        page.Find("#pr-insurance tr[data-from='2099-01-01'] .pr-i-delete").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-payroll/rules/HQ/insurance/2099-01-01")));
    }

    [Fact]
    public void AnInsuranceRowIsChangedWithItsVersionAndItsDateCannotChange()
    {
        var page = Open();

        page.Find("tr[data-from='2020-01-01'] .pr-i-edit").Click();
        page.Find("#pr-i-from").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#pr-i-max").Change("15000");
        page.Find("#pr-i-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/rules/HQ/insurance/2020-01-01")));
        var body = Api.BodyOf["/api/erp-payroll/rules/HQ/insurance/2020-01-01"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"maxWage\":15000");
        body.ShouldContain("\"employerRate\":18.75");
    }

    [Fact]
    public void ANewInsuranceRowIsSentWithoutAVersion()
    {
        var page = Open();

        page.Find("#pr-i-new").Click();
        page.Find("#pr-i-from").Change("2027-07-01");
        page.Find("#pr-i-min").Change("2400");
        page.Find("#pr-i-max").Change("15000");
        page.Find("#pr-i-employee").Change("11");
        page.Find("#pr-i-employer").Change("18.75");
        page.Find("#pr-i-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/rules/HQ/insurance/2027-07-01")));
        var body = Api.BodyOf["/api/erp-payroll/rules/HQ/insurance/2027-07-01"];
        body.ShouldNotContain("\"version\":0");
        body.ShouldContain("\"minWage\":2400");
    }

    [Fact]
    public void ATaxRowKeepsItsBracketsAndTheLastOneIsSentWithoutALimit()
    {
        var page = Open();

        page.Find("tr[data-from='2020-01-01'] .pr-t-edit").Click();
        page.FindAll(".pr-t-bracket").Count.ShouldBe(3);
        page.FindAll(".pr-t-upto").Count.ShouldBe(2); // the last has none
        page.FindAll(".pr-t-rate")[2].Change("17.5");
        page.Find("#pr-t-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-payroll/rules/HQ/tax/2020-01-01")));
        var body = Api.BodyOf["/api/erp-payroll/rules/HQ/tax/2020-01-01"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"personalExemption\":20000");
        body.ShouldContain("\"upTo\":40000,\"rate\":0");
        body.ShouldContain("\"upTo\":null,\"rate\":17.5");
    }

    [Fact]
    public void ABracketIsAddedBeforeTheOpenOne()
    {
        var page = Open();

        page.Find("#pr-t-new").Click();
        page.FindAll(".pr-t-bracket").Count.ShouldBe(1);
        page.Find("#pr-t-add").Click();
        page.FindAll(".pr-t-bracket").Count.ShouldBe(2);
        page.FindAll(".pr-t-upto").Count.ShouldBe(1);
        page.FindAll(".pr-t-bracket")[1].TextContent.ShouldContain("Everything above");
    }

    [Fact]
    public void ShowsTheTextInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#pr-insurance-card h2").TextContent.ShouldBe("التأمين الاجتماعي");
            page.Find("#pr-tax tr[data-from='2020-01-01']").TextContent.ShouldContain("كل ما يزيد");
        });
    }
}
