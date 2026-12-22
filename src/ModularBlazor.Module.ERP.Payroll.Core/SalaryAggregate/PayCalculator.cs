namespace ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

/// <summary>One line of a pay breakdown.</summary>
public sealed record PayLine(string Code, string NameEn, string NameAr, ComponentKind Kind, decimal Amount, bool IsTaxable, bool IsInsurable);

/// <summary>
/// A month's pay before the statutory insurance and income tax (P2): what each component comes to, and the totals those rules start from.
/// <c>Net</c> is gross minus the deductions of the structure only.
/// </summary>
public sealed record PayBreakdown(IReadOnlyList<PayLine> Lines)
{
    public decimal Gross => Lines.Where(l => l.Kind == ComponentKind.Earning).Sum(l => l.Amount);
    public decimal Taxable => Lines.Where(l => l.Kind == ComponentKind.Earning && l.IsTaxable).Sum(l => l.Amount);
    public decimal Insurable => Lines.Where(l => l.Kind == ComponentKind.Earning && l.IsInsurable).Sum(l => l.Amount);
    public decimal Deductions => Lines.Where(l => l.Kind == ComponentKind.Deduction).Sum(l => l.Amount);
    public decimal Net => Gross - Deductions;
}

/// <summary>Works out a structure's components for one employee: in the order they depend on each other, with the fixed amounts given.</summary>
public static class PayCalculator
{
    /// <summary>
    /// Checks that every component a line uses is in the structure and that none uses itself through others. Nothing is calculated.
    /// </summary>
    /// <returns>The components in the order they can be calculated in.</returns>
    /// <exception cref="DomainException">A component is missing or they use each other in a circle.</exception>
    public static IReadOnlyList<SalaryComponent> Order(IReadOnlyList<SalaryComponent> components)
    {
        var byCode = components.ToDictionary(c => c.Code);
        var done = new List<SalaryComponent>();
        var state = new Dictionary<string, int>(); // 1 = being visited, 2 = done

        void Visit(SalaryComponent component, Stack<string> path)
        {
            if (state.GetValueOrDefault(component.Code) == 2) return;
            if (state.GetValueOrDefault(component.Code) == 1)
                throw new DomainException($"The components use each other in a circle: {string.Join(" -> ", path.Reverse().SkipWhile(c => c != component.Code).Append(component.Code))}.");
            state[component.Code] = 1;
            path.Push(component.Code);
            foreach (var reference in component.References.Order())
            {
                if (!byCode.TryGetValue(reference, out var used))
                    throw new DomainException($"{component.Code} uses {reference}, which is not in the structure.");
                Visit(used, path);
            }
            path.Pop();
            state[component.Code] = 2;
            done.Add(component);
        }

        foreach (var component in components) Visit(component, []);
        return done;
    }

    /// <param name="components">The structure's components, in the structure's order.</param>
    /// <param name="fixedAmount">The amount of a fixed component (the employee's, else the structure's default); null when there is none.</param>
    /// <exception cref="DomainException">A fixed amount is missing, an amount comes out negative, or a formula cannot be calculated.</exception>
    public static PayBreakdown Calculate(IReadOnlyList<SalaryComponent> components, Func<string, decimal?> fixedAmount)
    {
        var amounts = new Dictionary<string, decimal>();
        foreach (var component in Order(components))
        {
            var amount = component.Calculation switch
            {
                CalculationKind.Fixed => fixedAmount(component.Code) ?? throw new DomainException($"{component.Code} needs an amount."),
                CalculationKind.Percent => Rules.Pay(amounts[component.BaseComponent!] * component.Percent / 100m),
                _ => Rules.Pay(Formula.Parse(component.FormulaText).Evaluate(code => amounts[code]))
            };
            if (amount < 0) throw new DomainException($"{component.Code} comes out negative ({amount:0.##}).");
            amounts[component.Code] = amount;
        }
        return new PayBreakdown([.. components.Select(c => new PayLine(c.Code, c.NameEn, c.NameAr, c.Kind, amounts[c.Code], c.IsTaxable, c.IsInsurable))]);
    }
}
