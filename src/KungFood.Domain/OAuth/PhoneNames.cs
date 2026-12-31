using System.Globalization;
using System.Text;

namespace KungFood.Domain.OAuth;

/// <summary>The name a phone gives itself when it signs in.</summary>
public static class PhoneNames
{
    public const int MaxLength = 60;
    public const string Unnamed = "Phone";

    /// <summary>
    /// Makes a name safe to show: no control or format characters, such as those that reverse the direction of text, single spaces, and at
    /// most <see cref="MaxLength"/> characters.
    /// </summary>
    public static string CleanPhoneName(string? given)
    {
        var name = new StringBuilder();
        var spaceWaits = false;
        foreach (var rune in (given ?? "").EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune) || LooksBlank(rune))
            {
                spaceWaits = name.Length > 0;
                continue;
            }
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format)
                continue;
            if (name.Length + (spaceWaits ? 1 : 0) + rune.Utf16SequenceLength > MaxLength)
                break;
            if (spaceWaits)
                name.Append(' ');
            spaceWaits = false;
            name.Append(rune.ToString());
        }
        var cleaned = name.ToString();
        return cleaned.EnumerateRunes().Any(CanBeSeen) ? cleaned : Unnamed;
    }

    /// <summary>Whether the character draws something by itself, which a space or a combining mark does not.</summary>
    private static bool CanBeSeen(Rune rune) =>
        Rune.IsLetterOrDigit(rune)
        || Rune.IsNumber(rune)
        || Rune.IsPunctuation(rune)
        || Rune.IsSymbol(rune);

    /// <summary>Whether the character draws nothing although it counts as a letter or a symbol: the Hangul fillers and the blank braille pattern.</summary>
    private static bool LooksBlank(Rune rune) =>
        rune.Value is 0x115F or 0x1160 or 0x3164 or 0xFFA0 or 0x2800;
}
