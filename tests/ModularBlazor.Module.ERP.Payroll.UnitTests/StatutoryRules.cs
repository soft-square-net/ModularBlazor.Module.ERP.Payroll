using ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;

namespace ModularBlazor.Module.ERP.Payroll.UnitTests;

/// <summary>The numbers below are illustrations to test the arithmetic, not the law's figures: the accountant enters those.</summary>
public sealed class StatutoryRules
{
    private static readonly DateOnly Start = new(2027, 1, 1);

    private static InsuranceRule Insurance() => InsuranceRule.Create(" hq ", Start, 2300, 14500, 11, 18.75m);

    private static TaxBracket[] Brackets() =>
    [
        new(40000, 0), new(55000, 10), new(70000, 15), new(200000, 20), new(400000, 22.5m), new(1200000, 25), new(null, 27.5m)
    ];

    private static TaxRule Tax() => TaxRule.Create("hq", Start, 20000, Brackets());

    [Fact]
    public void InsuranceIsTheSharesOfTheWageClampedBetweenTheLimits()
    {
        var rule = Insurance();

        StatutoryCalculator.Insurance(rule, 5000, true).ShouldBe(new InsuranceAmounts(5000, 550m, 937.50m));
        StatutoryCalculator.Insurance(rule, 1000, true).ShouldBe(new InsuranceAmounts(2300, 253m, 431.25m)); // raised to the lowest wage
        StatutoryCalculator.Insurance(rule, 20000, true).ShouldBe(new InsuranceAmounts(14500, 1595m, 2718.75m)); // cut to the highest
        StatutoryCalculator.Insurance(rule, 5000, false).ShouldBe(new InsuranceAmounts(0, 0, 0));
        StatutoryCalculator.Insurance(rule, 0, true).ShouldBe(new InsuranceAmounts(0, 0, 0));
    }

    [Fact]
    public void InsuranceSharesAreRoundedToTwoDecimals()
    {
        var rule = InsuranceRule.Create("hq", Start, 0, 100000, 11, 18.75m);

        StatutoryCalculator.Insurance(rule, 3333.33m, true).Employee.ShouldBe(366.67m); // 366.6663
        StatutoryCalculator.Insurance(rule, 3333.33m, true).Employer.ShouldBe(625m); // 624.999375
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(30000, 0)]
    [InlineData(40000, 0)]
    [InlineData(50000, 1000)]
    [InlineData(100000, 9750)]
    [InlineData(500000, 99750)]
    [InlineData(1300000, 302250)] // 74750 up to 400000, + 800000 * 25% + 100000 * 27.5%
    public void AnnualTaxAppliesEachRateOnlyToItsSlice(decimal income, decimal expected) =>
        StatutoryCalculator.AnnualTax(Brackets().Select(b => b).ToList(), income).ShouldBe(expected);

    [Fact]
    public void MonthlyTaxAnnualisesTheMonthAfterInsuranceAndTheExemption()
    {
        var rule = Tax();

        StatutoryCalculator.MonthlyTax(rule, 10000, 1100).ShouldBe(592.50m); // (8900 * 12 - 20000) = 86800 -> 7110 / 12
        StatutoryCalculator.MonthlyTax(rule, 2000, 220).ShouldBe(0m); // under the exemption
        StatutoryCalculator.MonthlyTax(rule, 0, 0).ShouldBe(0m);
        StatutoryCalculator.MonthlyTax(rule, 100, 500).ShouldBe(0m); // insurance larger than the pay never makes a negative base
    }

    [Fact]
    public void InsuranceRowsAreCheckedAndChangedWithTheVersion()
    {
        var rule = Insurance();

        (rule.CompanyCode, rule.EffectiveFrom, rule.Version).ShouldBe(("HQ", Start, 0));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, -1, 100, 11, 18));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 500, 400, 11, 18)); // highest under the lowest
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 0, 0, 11, 18));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 100, 400, 100.5m, 18));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 100, 400, 11, -1));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 100, 400, 11.123m, 18));
        Should.Throw<DomainException>(() => InsuranceRule.Create("hq", Start, 100.123m, 400, 11, 18));
        Should.Throw<DomainException>(() => rule.Update(100, 50, 11, 18));
        rule.Update(2400, 15000, 11, 18.75m);
        (rule.MinWage, rule.MaxWage, rule.Version).ShouldBe((2400m, 15000m, 1));
    }

    [Fact]
    public void ATaxRowNeedsRisingLimitsAndAnOpenLastBracket()
    {
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, []));
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(1000, 0)])); // the last one must be open
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(null, 10), new(null, 20)])); // only the last may be open
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(1000, 0), new(1000, 10), new(null, 20)])); // not rising
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(2000, 0), new(1000, 10), new(null, 20)]));
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(0, 0), new(null, 20)]));
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [new(1000, 101), new(null, 20)]));
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, -5, [new(null, 20)]));
        Should.Throw<DomainException>(() => TaxRule.Create("hq", Start, 0, [.. Enumerable.Range(1, TaxRule.MaxBrackets).Select(i => new TaxBracket(i * 1000, 1)), new(null, 2)]));
        var rule = TaxRule.Create("hq", Start, 0, [new(null, 20)]);
        rule.Update(100, [new(1000, 0), new(null, 10)]);
        (rule.PersonalExemption, rule.Brackets.Count, rule.Version).ShouldBe((100m, 2, 1));
    }
}
