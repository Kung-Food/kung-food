using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Pantry;

public class ReadingPantryAmounts
{
    [Test]
    [Arguments("6", 6, 1, null)]
    [Arguments("500 g", 500, 1, "g")]
    [Arguments("500g", 500, 1, "g")]
    [Arguments("1 1/2 lb", 3, 2, "lb")]
    [Arguments("½ cup", 1, 2, "cup")]
    [Arguments("2.5 litres", 5, 2, "l")]
    [Arguments("3 fl oz", 3, 1, "floz")]
    [Arguments("1 cup-metric", 1, 1, "cup-metric")]
    [Arguments("  0.1 kg ", 1, 10, "kg")]
    public async Task A_number_with_or_without_a_unit_is_read_exactly(
        string text,
        int numerator,
        int denominator,
        string? unit
    )
    {
        await Assert.That(PantryAmounts.TryReadAmount(text, out var amount)).IsTrue();
        await Assert
            .That(amount)
            .IsEqualTo(
                Quantity.Exact(
                    new Rational(numerator, denominator),
                    unit is null ? null : Unit.Find(unit)
                )
            );
    }

    [Test]
    [Arguments("a few")]
    [Arguments("2 cans")]
    [Arguments("0")]
    [Arguments("1/0 g")]
    [Arguments("-1")]
    [Arguments("1-2 cups")]
    [Arguments("g")]
    [Arguments("2 cups of flour")]
    [Arguments("1000000001 g")]
    [Arguments("1/1000000001")]
    [Arguments("")]
    public async Task Anything_else_is_not_an_amount(string text)
    {
        await Assert.That(PantryAmounts.TryReadAmount(text, out var amount)).IsFalse();
        await Assert.That(amount).IsNull();
    }

    [Test]
    public async Task Every_unit_is_written_so_that_reading_it_back_gives_the_same_amount()
    {
        Rational[] numbers = [1, 6, new(3, 2), new(2, 3), new(1001, 1000), new(1, 1_000_000_000)];
        List<Unit?> units = [null, .. Unit.All];

        foreach (var unit in units)
        foreach (var number in numbers)
        {
            var amount = Quantity.Exact(number, unit);
            var written = PantryAmounts.WriteAmount(amount);

            await Assert.That(PantryAmounts.TryReadAmount(written, out var read)).IsTrue();
            await Assert.That(read).IsEqualTo(amount).Because(written);
        }
    }

    [Test]
    public async Task An_amount_is_written_as_a_person_writes_it()
    {
        await Assert
            .That(PantryAmounts.WriteAmount(Quantity.Exact(new Rational(3, 2), Unit.Pound)))
            .IsEqualTo("1 1/2 lb");
        await Assert.That(PantryAmounts.WriteAmount(Quantity.Exact(6))).IsEqualTo("6");
    }
}
