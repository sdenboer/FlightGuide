using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Tests.Settings;

public class KeyCombinationTests
{
    private const int Shift = 0x10;
    private const int Ctrl = 0x11;
    private const int Alt = 0x12;
    private const int F12 = 0x7B;
    private const int LeftShift = 0xA0;

    [Fact]
    public void The_modifiers_come_first_in_a_fixed_order()
    {
        Assert.Equal("Ctrl+Alt+Shift+F12", KeyCombination.Of(F12, Shift, Alt, Ctrl).Name);
    }

    [Theory]
    [InlineData("F12", new[] { F12 })]
    [InlineData("Shift+F12", new[] { Shift, F12 })]
    [InlineData("shift + ctrl + f12", new[] { Ctrl, Shift, F12 })]
    public void A_name_gives_its_keys(string name, int[] codes)
    {
        Assert.Equal(codes, KeyCombination.Parse(name).Codes);
    }

    [Theory]
    [InlineData("Shift+Banana")]
    [InlineData("Shift+")]
    public void A_name_with_an_unknown_key_is_an_error(string name)
    {
        Assert.Throws<ArgumentException>(() => KeyCombination.Parse(name));
    }

    [Theory]
    [InlineData("F12", "F12", true)]
    [InlineData("F12", "Shift+F12", true)]
    [InlineData("Ctrl+Shift+F12", "Shift+F12", true)]
    [InlineData("Ctrl+F12", "Shift+F12", false)]
    [InlineData("Shift+F11", "Shift+F12", false)]
    public void Two_overlap_when_one_is_a_part_of_the_other(string one, string other, bool overlaps)
    {
        Assert.Equal(overlaps, KeyCombination.Parse(one).Overlaps(KeyCombination.Parse(other)));
    }

    [Fact]
    public void Picking_waits_for_the_key_after_the_modifiers()
    {
        var picker = new KeyCombinationPicker([]);

        Assert.Null(picker.Look(Down(Shift, LeftShift)));
        Assert.Null(picker.Look(Down(Shift, LeftShift, Ctrl)));
        Assert.Equal("Ctrl+Shift+F12", picker.Look(Down(Shift, LeftShift, Ctrl, F12))?.Name);
    }

    [Fact]
    public void Modifiers_by_themselves_are_picked_when_you_let_go()
    {
        var picker = new KeyCombinationPicker([]);

        Assert.Null(picker.Look(Down(Ctrl, Alt)));
        Assert.Equal("Ctrl+Alt", picker.Look(Down(Ctrl))?.Name);
    }

    [Fact]
    public void A_key_that_was_already_down_counts_only_after_letting_go()
    {
        var picker = new KeyCombinationPicker([F12]);

        Assert.Null(picker.Look(Down(F12)));
        Assert.Null(picker.Look(Down()));
        Assert.Equal("F12", picker.Look(Down(F12))?.Name);
    }

    private static HashSet<int> Down(params int[] codes) => [.. codes];
}
