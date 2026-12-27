namespace KungFood.Kitchen;

/// <summary>Display rounding for counts: whole or half items, or exactly a quarter or three quarters of one, never zero for a nonzero amount.</summary>
internal static class CountDisplay
{
    private static readonly Rational Quarter = new(1, 4);
    private static readonly Rational Half = new(1, 2);
    private static readonly Rational ThreeQuarters = new(3, 4);

    public static DisplayAmount RoundCount(Rational count)
    {
        var rounded =
            count == Quarter || count == ThreeQuarters
                ? count
                : RationalRounding.RoundToNearest(count, Half);
        if (count.Sign > 0 && rounded.Sign == 0)
        {
            rounded = Quarter;
        }
        return new DisplayAmount(
            DisplayForm.Measure,
            [new DisplayTerm(rounded, null)],
            rounded == count
        );
    }
}
