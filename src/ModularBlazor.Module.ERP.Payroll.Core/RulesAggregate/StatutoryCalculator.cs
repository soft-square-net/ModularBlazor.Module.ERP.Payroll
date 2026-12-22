namespace ModularBlazor.Module.ERP.Payroll.Core.RulesAggregate;

/// <summary>Social insurance of one month.</summary>
public sealed record InsuranceAmounts(decimal Wage, decimal Employee, decimal Employer);

/// <summary>
/// The two statutory deductions from a month's pay, worked out from the rule rows in force. The assumptions the accountant should confirm:
/// the insurable wage is clamped between the rule's lowest and highest wage; the employee's share is deducted before income tax; and the monthly tax is the annual
/// tax of (taxable pay minus the employee's insurance) times 12, less the personal exemption, divided by 12.
/// </summary>
public static class StatutoryCalculator
{
    /// <summary>Insurance on an insurable wage. Nothing is taken if the employee is not insured or has no insurable pay.</summary>
    public static InsuranceAmounts Insurance(InsuranceRule rule, decimal insurable, bool isInsured)
    {
        if (!isInsured || insurable <= 0) return new InsuranceAmounts(0, 0, 0);
        var wage = Math.Min(Math.Max(insurable, rule.MinWage), rule.MaxWage);
        return new InsuranceAmounts(wage, Rules.Pay(wage * rule.EmployeeRate / 100), Rules.Pay(wage * rule.EmployerRate / 100));
    }

    /// <summary>The tax of a year's taxable income through the brackets (exemption already taken off).</summary>
    public static decimal AnnualTax(IReadOnlyList<TaxBracket> brackets, decimal annualIncome)
    {
        decimal tax = 0, from = 0;
        foreach (var bracket in brackets)
        {
            if (annualIncome <= from) break;
            var top = bracket.UpTo ?? decimal.MaxValue;
            tax += (Math.Min(annualIncome, top) - from) * bracket.Rate / 100;
            from = top;
        }
        return tax;
    }

    /// <summary>Income tax of a month, from its taxable pay and the employee's insurance share.</summary>
    public static decimal MonthlyTax(TaxRule rule, decimal monthlyTaxable, decimal employeeInsurance)
    {
        var annual = Math.Max(0, (monthlyTaxable - employeeInsurance) * 12 - rule.PersonalExemption);
        return Rules.Pay(AnnualTax(rule.Brackets, annual) / 12);
    }
}
