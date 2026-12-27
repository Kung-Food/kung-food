using System.Numerics;
using KungFood.Kitchen;

namespace KungFood.Domain.Pantry;

/// <summary>A pantry amount as a person writes it: a number, or a number and a unit, such as "1 1/2 lb". Always exact.</summary>
public static class PantryAmounts
{
    private const int TextMaxLength = 100;

    /// <summary>
    /// Reads an amount above 0 whose parts are at most <see cref="PantryRules.AmountPartMax"/>; false for anything else.
    /// </summary>
    public static bool TryReadAmount(string text, out Quantity? amount)
    {
        amount = null;
        var written = text.Trim();
        if (written.Length > TextMaxLength)
            return false;

        for (var end = written.Length; end > 0; end--)
        {
            if (IngredientLineParser.ParseAmount(written[..end]) is not { } number)
                continue;
            var rest = written[end..].Trim();
            var unit =
                rest.Length == 0 ? null : IngredientLineParser.FindUnit(rest) ?? Unit.Find(rest);
            if (rest.Length > 0 && unit is null)
                continue;
            return number.Numerator <= PantryRules.AmountPartMax
                && number.Denominator <= PantryRules.AmountPartMax
                && PantryRules.TryParseAmount(
                    (long)number.Numerator,
                    (long)number.Denominator,
                    unit?.Code,
                    out amount
                );
        }
        return false;
    }

    /// <summary>Writes an exact amount so that <see cref="TryReadAmount"/> gives it back.</summary>
    public static string WriteAmount(Quantity amount)
    {
        var whole = BigInteger.DivRem(
            amount.Lo.Numerator,
            amount.Lo.Denominator,
            out var remainder
        );
        var fraction = $"{remainder}/{amount.Lo.Denominator}";
        var number =
            remainder.IsZero ? whole.ToString()
            : whole.IsZero ? fraction
            : $"{whole} {fraction}";
        return amount.Unit is null ? number : $"{number} {amount.Unit.Code}";
    }
}
