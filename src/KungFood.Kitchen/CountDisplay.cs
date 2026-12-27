namespace KungFood.Kitchen;

/// <summary>Display rounding for counts: the nearest eighth or third under one, the nearest half from one, never zero for a nonzero amount.</summary>
internal static class CountDisplay
{
    private static readonly Rational Half = new(1, 2);
    private static readonly Rational[] PartsOfOne =
    [
        new(1, 8),
        new(1, 4),
        new(1, 3),
        new(3, 8),
        Half,
        new(5, 8),
        new(2, 3),
        new(3, 4),
        new(7, 8),
        Rational.One,
    ];

    public static DisplayAmount RoundCount(Rational count)
    {
        var rounded =
            count.Sign > 0 && count < Rational.One
                ? RoundToPartOfOne(count)
                : RationalRounding.RoundToNearest(count, Half);
        return new DisplayAmount(
            DisplayForm.Measure,
            [new DisplayTerm(rounded, null)],
            rounded == count
        );
    }

    /// <summary>The eighth or third nearest a count between zero and one; halfway rounds up.</summary>
    private static Rational RoundToPartOfOne(Rational count)
    {
        var nearest = PartsOfOne[0];
        foreach (var part in PartsOfOne)
        {
            if (count * 2 >= nearest + part)
            {
                nearest = part;
            }
        }
        return nearest;
    }
}
