using FlightGuide.Web;

namespace FlightGuide.Tests.Web;

public class WindowsAccentTests
{
    [Fact]
    public void The_pages_get_the_darker_shade_that_Windows_uses_on_light()
    {
        var palette = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();

        Assert.Equal("#101112", WindowsAccent.Shade(palette));
        Assert.Null(WindowsAccent.Shade(null));
    }
}
