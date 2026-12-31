using KungFood.Domain.OAuth;

namespace KungFood.Specs.Rules.OAuth;

public class CleaningAPhonesName
{
    [Test]
    [Arguments("Sam's phone", "Sam's phone")]
    [Arguments("\U0001F600", "\U0001F600")]
    [Arguments("\u2764\ufe0f", "\u2764\ufe0f")]
    [Arguments("  Sam's \t\n  phone  ", "Sam's phone")]
    [Arguments("Sam\u00a0\u2028phone", "Sam phone")]
    [Arguments("Sa\u0000m\u0007\u009f", "Sam")]
    [Arguments("Sam\u202e's \u2066phone\u2069\u200f\u200b\ufeff", "Sam's phone")]
    [Arguments("Sam \u202e phone", "Sam phone")]
    [Arguments("Sam\u115f\u1160phone", "Sam phone")]
    [Arguments("Sam\u3164phone\uffa0", "Sam phone")]
    [Arguments("\u2800Sam\u2800phone", "Sam phone")]
    public async Task Hidden_characters_are_removed_and_space_is_tidied(
        string given,
        string expected
    )
    {
        await Assert.That(PhoneNames.CleanPhoneName(given)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("\u202e\u200b\u0001")]
    [Arguments("\u115f\u1160\u3164\uffa0\u2800")]
    [Arguments("\ufe0f")]
    [Arguments("\u0301 \ufe0f\u034f")]
    public async Task A_name_with_nothing_left_is_Phone(string? given)
    {
        await Assert.That(PhoneNames.CleanPhoneName(given)).IsEqualTo("Phone");
    }

    [Test]
    public async Task A_long_name_is_cut_at_60_characters()
    {
        await Assert
            .That(PhoneNames.CleanPhoneName(new string('a', 61)))
            .IsEqualTo(new string('a', 60));
    }

    [Test]
    public async Task A_name_is_never_cut_through_the_two_halves_of_one_character()
    {
        var name = new string('a', 59) + "\U0001F600tail";

        await Assert.That(PhoneNames.CleanPhoneName(name)).IsEqualTo(new string('a', 59));
    }

    [Test]
    public async Task A_cut_that_falls_after_a_space_leaves_no_space_at_the_end()
    {
        var name = new string('a', 59) + " b";

        await Assert.That(PhoneNames.CleanPhoneName(name)).IsEqualTo(new string('a', 59));
    }
}
