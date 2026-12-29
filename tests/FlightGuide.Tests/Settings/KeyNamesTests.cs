using FlightGuide.Core.Domain.Settings;

namespace FlightGuide.Tests.Settings;

public class KeyNamesTests
{
    [Theory]
    [InlineData(0x7B, "F12")]
    [InlineData(0x70, "F1")]
    [InlineData(0x41, "A")]
    [InlineData(0x35, "5")]
    [InlineData(0x65, "Numpad 5")]
    [InlineData(0x20, "Space")]
    [InlineData(0xE9, "key 233")]
    public void A_key_and_its_name(int code, string name)
    {
        Assert.Equal(name, KeyNames.NameOf(code));
        Assert.Equal(code, KeyNames.CodeOf(name));
    }

    [Fact]
    public void Names_do_not_care_about_case()
    {
        Assert.Equal(0x7B, KeyNames.CodeOf("f12"));
    }

    [Fact]
    public void A_name_nobody_knows_says_what_to_do()
    {
        var problem = Assert.Throws<ArgumentException>(() => KeyNames.CodeOf("Banana"));

        Assert.Contains("set it again on the FlightGuide page", problem.Message);
    }
}
