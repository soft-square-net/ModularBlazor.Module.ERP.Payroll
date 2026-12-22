using ModularBlazor.Module.ERP.Payroll.Admin.Pages;

namespace ModularBlazor.Module.ERP.Payroll.Admin.Tests;

public sealed class PayslipPageTests : PayrollTestContext
{
    private IRenderedComponent<Payslip> Open()
    {
        var page = Render<Payslip>(p => p.Add(x => x.Company, "HQ").Add(x => x.Year, 2027).Add(x => x.Month, 6).Add(x => x.Employee, "E-001"));
        page.WaitForAssertion(() => page.Find("#pr-payslip"));
        return page;
    }

    [Fact]
    public void ShowsTheLinesTheTotalsAndTheNetPay()
    {
        var page = Open();

        page.Find("#pr-payslip-employee").TextContent.ShouldContain("Mona Adel");
        page.Find("#pr-payslip-days").TextContent.ShouldBe("27 of 30");
        page.Find("#pr-payslip-lines tr[data-code='BASIC']").TextContent.ShouldContain("5,400.00");
        page.Find("#pr-payslip-lines tr[data-code='LOAN']").TextContent.ShouldContain("300.00");
        page.Find("#pr-payslip-lines tr[data-code='INSURANCE']").TextContent.ShouldContain("594.00");
        page.Find("#pr-payslip-lines tr[data-code='TAX']").TextContent.ShouldContain("90.00");
        page.Find("#pr-payslip-totals").TextContent.ShouldContain("984.00"); // 300 + 594 + 90
        page.Find("#pr-payslip-net").TextContent.ShouldContain("4,416.00");
        page.Find("#pr-payslip-employer").TextContent.ShouldContain("1,012.50");
        page.Find("#pr-slip-print").TextContent.ShouldBe("Print");
    }

    [Fact]
    public void ARunNotApprovedYetSaysSoOnThePaper()
    {
        var page = Open();

        page.Find("#pr-payslip-draft").TextContent.ShouldContain("Not approved yet");

        Api.Answers["/api/erp-payroll/runs/HQ/2027/6/payslips/E-001"] = Api.Answers["/api/erp-payroll/runs/HQ/2027/6/payslips/E-001"].Replace("\"calculated\"", "\"approved\"");
        var approved = Open();
        approved.FindAll("#pr-payslip-draft").Count.ShouldBe(0);
    }

    [Fact]
    public void ShowsTheNamesAndLabelsInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#pr-payslip-employee").TextContent.ShouldContain("منى عادل");
            page.Find("#pr-payslip-lines tr[data-code='BASIC']").TextContent.ShouldContain("الأجر الأساسي");
            page.Find("#pr-slip-print").TextContent.ShouldBe("طباعة");
        });
    }
}
