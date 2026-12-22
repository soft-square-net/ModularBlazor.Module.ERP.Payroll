namespace ModularBlazor.Module.ERP.Payroll.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>The largest quantity or value a decimal(19,4) column holds, kept well under so sums fit.</summary>
    public const decimal MaxAmount = 999_999_999_999m;

    /// <summary>A value in the company's currency: four decimals, halves away from zero.</summary>
    public static decimal Money(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);

    /// <summary>A cost of one unit: six decimals.</summary>
    public static decimal Cost(decimal value) => decimal.Round(value, 6, MidpointRounding.AwayFromZero);

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>A name used inside formulas: starts with a letter, then English letters, digits or underscores; upper case.</summary>
    public static string Identifier(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length is > 0 && text.Length <= maxLength && char.IsAsciiLetter(text[0]) && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or underscores, and starts with a letter.");
    }

    /// <summary>A pay amount: two decimals, halves away from zero.</summary>
    public static decimal Pay(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>A percentage from 0 to 100 with at most two decimals.</summary>
    public static decimal Rate(decimal value, string what) =>
        value is >= 0 and <= 100 && value == Pay(value) ? value : throw new DomainException($"{what} is a percentage from 0 to 100 with at most two decimals.");

    /// <summary>A money amount in a rule table: not negative, within range, two decimals.</summary>
    public static decimal RuleAmount(decimal value, string what) =>
        value is >= 0 and <= MaxAmount && value == Pay(value) ? value : throw new DomainException($"{what} is not negative and has at most two decimals.");

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }
}
