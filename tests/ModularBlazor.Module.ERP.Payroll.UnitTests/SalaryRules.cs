using ModularBlazor.Module.ERP.Payroll.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.PayAggregate;
using ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

namespace ModularBlazor.Module.ERP.Payroll.UnitTests;

public sealed class FormulaTests
{
    private static decimal Eval(string text, params (string Code, decimal Value)[] values) =>
        Formula.Parse(text).Evaluate(code => values.First(v => v.Code == code).Value);

    [Theory]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(1 + 2) * 3", 9)]
    [InlineData("10 - 4 - 3", 3)]
    [InlineData("100 / 4 / 5", 5)]
    [InlineData("-3 + 5", 2)]
    [InlineData("2 * -3", -6)]
    [InlineData("--4", 4)]
    [InlineData("MIN(5, 3)", 3)]
    [InlineData("max(5, 3 * 2)", 6)]
    [InlineData("MIN(MAX(1, 2), 10) + 0.5", 2.5)]
    [InlineData(".5 * 4", 2)]
    public void ItCalculatesWithTheUsualPrecedence(string text, decimal expected) => Eval(text).ShouldBe(expected);

    [Fact]
    public void ItUsesTheAmountsOfOtherComponentsAndKnowsWhichOnes()
    {
        var formula = Formula.Parse("basic * 0.1 + MIN(Transport, 200)");

        formula.Variables.ShouldBe(["BASIC", "TRANSPORT"], ignoreOrder: true);
        formula.Evaluate(code => code == "BASIC" ? 5000 : 350).ShouldBe(700m);
        Formula.Parse("12 * 3").Variables.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1 +")]
    [InlineData("1 + * 2")]
    [InlineData("(1 + 2")]
    [InlineData("1 + 2)")]
    [InlineData("1 2")]
    [InlineData("1.2.3")]
    [InlineData("SQRT(4)")]
    [InlineData("MIN(1)")]
    [InlineData("MIN(1, 2, 3)")]
    [InlineData("MIN 1, 2")]
    [InlineData("1 $ 2")]
    [InlineData("A.B")]
    public void ABadFormulaIsRefusedWithAMessage(string text) => Should.Throw<DomainException>(() => Formula.Parse(text));

    [Fact]
    public void AVeryLongOrDeeplyNestedFormulaIsRefused()
    {
        Should.Throw<DomainException>(() => Formula.Parse(new string('1', Formula.MaxLength + 1)));
        Should.Throw<DomainException>(() => Formula.Parse(new string('(', 40) + "1" + new string(')', 40)));
        Should.NotThrow(() => Formula.Parse(new string('(', 10) + "1" + new string(')', 10)));
    }

    [Fact]
    public void DivisionByZeroAndOverflowAreDomainErrors()
    {
        Should.Throw<DomainException>(() => Eval("1 / (2 - 2)"));
        Should.Throw<DomainException>(() => Eval("79228162514264337593543950335 * 10"));
    }

    [Fact]
    public void ItCannotRunAnythingElse()
    {
        // identifiers are only looked up as component amounts: there are no calls, members or strings to exploit
        Should.Throw<DomainException>(() => Formula.Parse("System.Environment.Exit(1)"));
        Should.Throw<DomainException>(() => Formula.Parse("\"x\""));
    }
}

public sealed class SalaryRules
{
    private static ComponentDetails Fixed(string name = "Basic", ComponentKind kind = ComponentKind.Earning, bool taxable = true, bool insurable = true) =>
        new(name, null, kind, CalculationKind.Fixed, null, 0, null, taxable, insurable);

    private static ComponentDetails Percent(string of, decimal percent, bool taxable = true, bool insurable = false) =>
        new("Pct", null, ComponentKind.Earning, CalculationKind.Percent, of, percent, null, taxable, insurable);

    private static ComponentDetails Calc(string formula, ComponentKind kind = ComponentKind.Earning, bool taxable = false) =>
        new("Calc", null, kind, CalculationKind.Formula, null, 0, formula, taxable, false);

    private static SalaryComponent C(string code, ComponentDetails d) => SalaryComponent.Create(" hq ", code, d);

    [Fact]
    public void AComponentNormalisesItsCodesAndNames()
    {
        var c = C(" basic_1 ", Fixed());

        (c.CompanyCode, c.Code, c.NameAr, c.IsActive, c.Version).ShouldBe(("HQ", "BASIC_1", "Basic", true, 0));
        c.References.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("1BASIC")]
    [InlineData("BASIC-1")]
    [InlineData("BASIC PAY")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU")]
    public void ACodeIsAnIdentifierBecauseFormulasUseIt(string code) => Should.Throw<DomainException>(() => C(code, Fixed()));

    [Fact]
    public void ADeductionIsNeverTaxableOrInsurable()
    {
        Should.Throw<DomainException>(() => C("loan", Fixed(kind: ComponentKind.Deduction)));
        Should.Throw<DomainException>(() => C("loan", Fixed(kind: ComponentKind.Deduction, taxable: false, insurable: true)));
        Should.NotThrow(() => C("loan", Fixed(kind: ComponentKind.Deduction, taxable: false, insurable: false)));
    }

    [Fact]
    public void EachCalculationKindAllowsOnlyItsOwnFields()
    {
        Should.Throw<DomainException>(() => C("a", Fixed() with { Percent = 5 }));
        Should.Throw<DomainException>(() => C("a", Fixed() with { Formula = "1" }));
        Should.Throw<DomainException>(() => C("a", Percent("basic", 10) with { Formula = "1" }));
        Should.Throw<DomainException>(() => C("a", Percent("a", 10))); // of itself
        Should.Throw<DomainException>(() => C("a", Percent("basic", 0)));
        Should.Throw<DomainException>(() => C("a", Percent("basic", 1000.5m)));
        Should.Throw<DomainException>(() => C("a", Percent("basic", 10.123m)));
        Should.Throw<DomainException>(() => C("a", Percent(" ", 10)));
        Should.Throw<DomainException>(() => C("a", Calc("a * 2"))); // of itself
        Should.Throw<DomainException>(() => C("a", Calc("1 +")));
        Should.Throw<DomainException>(() => C("a", Calc("1") with { Percent = 3 }));
        C("h", Percent("basic", 25.5m)).References.ShouldBe(["BASIC"]);
        C("t", Calc("MIN(basic * 0.1, other)")).References.ShouldBe(["BASIC", "OTHER"], ignoreOrder: true);
    }

    [Fact]
    public void AnUpdateBumpsTheVersionOnlyWhenItPasses()
    {
        var c = C("basic", Fixed());

        c.Update(Fixed("Basic pay"), false);
        Should.Throw<DomainException>(() => c.Update(Percent("basic", 5), true)); // of itself

        (c.NameEn, c.IsActive, c.Version).ShouldBe(("Basic pay", false, 1));
    }

    [Fact]
    public void AStructureNeedsComponentsOnceEachAndCleanDefaults()
    {
        var s = SalaryStructure.Create("hq", " staff ", "Staff", null, [new StructureLine("basic", 5000), new StructureLine("HOUSING", null)]);

        (s.Code, s.CompanyCode).ShouldBe(("STAFF", "HQ"));
        s.Lines.Select(l => l.ComponentCode).ShouldBe(["BASIC", "HOUSING"]);
        Should.Throw<DomainException>(() => SalaryStructure.Create("hq", "s", "S", null, []));
        Should.Throw<DomainException>(() => SalaryStructure.Create("hq", "s", "S", null, [new StructureLine("a", null), new StructureLine("A", null)]));
        Should.Throw<DomainException>(() => SalaryStructure.Create("hq", "s", "S", null, [new StructureLine("a", -1)]));
        Should.Throw<DomainException>(() => SalaryStructure.Create("hq", "s", "S", null, [new StructureLine("a", 1.005m)]));
        Should.Throw<DomainException>(() => SalaryStructure.Create("hq", "s", "S", null, [.. Enumerable.Range(0, SalaryStructure.MaxLines + 1).Select(i => new StructureLine($"C{i}", null))]));
        s.Update("Staff 2", null, [new StructureLine("basic", null)], false);
        (s.Lines.Count, s.IsActive, s.Version).ShouldBe((1, false, 1));
    }

    private static SalaryComponent[] Typical() =>
    [
        C("basic", Fixed("Basic")),
        C("housing", Percent("basic", 20)),
        C("transport", Calc("MIN(basic * 0.05, 300)", taxable: true)),
        C("bonus", Fixed("Bonus", taxable: true, insurable: false)),
        C("loan", Fixed("Loan", ComponentKind.Deduction, false, false)),
        C("fine", Calc("loan / 10", ComponentKind.Deduction))
    ];

    [Fact]
    public void ThePayIsWorkedOutInTheOrderOfDependenceAndKeptInTheStructuresOrder()
    {
        var amounts = new Dictionary<string, decimal> { ["BASIC"] = 5000m, ["BONUS"] = 250m, ["LOAN"] = 400m };

        var pay = PayCalculator.Calculate(Typical(), code => amounts.GetValueOrDefault(code));

        pay.Lines.Select(l => (l.Code, l.Amount)).ShouldBe([("BASIC", 5000m), ("HOUSING", 1000m), ("TRANSPORT", 250m), ("BONUS", 250m), ("LOAN", 400m), ("FINE", 40m)]);
        (pay.Gross, pay.Deductions, pay.Net).ShouldBe((6500m, 440m, 6060m));
        pay.Taxable.ShouldBe(5000m + 1000m + 250m + 250m);
        pay.Insurable.ShouldBe(5000m); // only BASIC is flagged insurable
    }

    [Fact]
    public void AComponentCanComeBeforeTheOneItUses()
    {
        var order = PayCalculator.Order([C("housing", Percent("basic", 20)), C("basic", Fixed())]);

        order.Select(c => c.Code).ShouldBe(["BASIC", "HOUSING"]);
    }

    [Fact]
    public void AMissingComponentOrACircleIsRefusedAndSaysWhich()
    {
        var missing = Should.Throw<DomainException>(() => PayCalculator.Order([C("housing", Percent("basic", 20))]));
        var circle = Should.Throw<DomainException>(() => PayCalculator.Order([C("a", Percent("b", 5)), C("b", Calc("c + 1")), C("c", Percent("a", 5))]));

        missing.Message.ShouldContain("HOUSING uses BASIC");
        circle.Message.ShouldContain("circle");
        circle.Message.ShouldContain("A");
    }

    [Fact]
    public void AFixedComponentWithoutAnAmountOrANegativeResultIsRefused()
    {
        Should.Throw<DomainException>(() => PayCalculator.Calculate(Typical(), _ => null)).Message.ShouldContain("needs an amount");
        Should.Throw<DomainException>(() => PayCalculator.Calculate([C("basic", Fixed()), C("odd", Calc("basic - 100"))], _ => 50m)).Message.ShouldContain("negative");
        Should.Throw<DomainException>(() => PayCalculator.Calculate([C("basic", Fixed()), C("odd", Calc("1 / (basic - basic)"))], _ => 50m)).Message.ShouldContain("zero");
    }

    [Fact]
    public void AmountsAreRoundedToTwoDecimalsAwayFromZero()
    {
        var pay = PayCalculator.Calculate([C("basic", Fixed()), C("part", Percent("basic", 33.33m))], _ => 100.05m);

        pay.Lines[1].Amount.ShouldBe(33.35m); // 33.346665 -> 33.35
    }

    [Fact]
    public void PayIsDatedKeepsItsAmountsAndRefusesBadOnes()
    {
        var p = EmployeePay.Create(" hq ", " e-001 ", new DateOnly(2027, 1, 1), "staff", [new PayAmount("basic", 5000), new PayAmount("BONUS", 250.5m)]);

        (p.CompanyCode, p.EmployeeNumber, p.StructureCode, p.AmountOf("BASIC"), p.AmountOf("LOAN")).ShouldBe(("HQ", "E-001", "STAFF", 5000m, null));
        Should.Throw<DomainException>(() => EmployeePay.Create("hq", "e", new DateOnly(2027, 1, 1), "s", [new PayAmount("a", 1), new PayAmount("A", 2)]));
        Should.Throw<DomainException>(() => EmployeePay.Create("hq", "e", new DateOnly(2027, 1, 1), "s", [new PayAmount("a", -1)]));
        Should.Throw<DomainException>(() => EmployeePay.Create("hq", "e", new DateOnly(2027, 1, 1), "s", [new PayAmount("a", 1.234m)]));
        p.Update("managers", [new PayAmount("basic", 9000)]);
        (p.StructureCode, p.Amounts.Count, p.Version, p.EffectiveFrom).ShouldBe(("MANAGERS", 1, 1, new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void ACopyIgnoresAnOlderVersionThanItHas()
    {
        var e = EmployeeCopy.Create(" hq ", " e-001 ", "Mona", "منى", "active", new DateOnly(2020, 1, 1), null, 2);

        e.Apply("Old", "قديم", "left", new DateOnly(2020, 1, 1), new DateOnly(2021, 1, 1), 1).ShouldBeFalse();
        e.Apply("Mona A", "منى", "on-leave", new DateOnly(2020, 1, 1), null, 3).ShouldBeTrue();

        (e.CompanyCode, e.Number, e.NameEn, e.Status, e.SourceVersion).ShouldBe(("HQ", "E-001", "Mona A", "on-leave", 3));
        var c = ContractCopy.Create("hq", "e-001", 1, "permanent", new DateOnly(2020, 1, 1), null, "Editor", "محرر", 5, false, 0);
        c.Covers(new DateOnly(2030, 1, 1)).ShouldBeTrue();
        c.Apply("permanent", new DateOnly(2020, 1, 1), new DateOnly(2025, 6, 30), "Editor", "محرر", 5, true, 1).ShouldBeTrue();
        (c.Covers(new DateOnly(2025, 6, 30)), c.Covers(new DateOnly(2025, 7, 1)), c.Covers(new DateOnly(2019, 12, 31))).ShouldBe((true, false, false));
    }
}
