using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using FlightGuide.Desktop;

namespace FlightGuide.Tests.Web;

public class AppIconTests
{
    private const int HeaderLength = 6;
    private const int EntryLength = 16;
    private const int PictureCountAt = 4;

    [Fact]
    public void The_file_has_a_picture_for_every_size_that_Windows_shows()
    {
        const byte Size256 = 0;        // how the .ico format writes 256

        var file = IconFile();

        Assert.Equal([16, 20, 24, 32, 40, 48, 64, Size256], EntryStarts(file).Select(start => file[start]));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(40)]
    [InlineData(48)]
    [InlineData(64)]
    public void The_window_and_the_tray_get_the_picture_that_was_drawn_for_their_size(int size)
    {
        using var file = new Icon(typeof(FlightGuideWindow), "FlightGuide.ico");
        using var icon = new Icon(file, size, size);
        using var shown = icon.ToBitmap();
        using var drawn = PictureInFile(size);

        Assert.Equal(Pixels(drawn), Pixels(shown));
    }

    /// <summary>The picture as it is in the .ico file: a header, one entry per picture, then the pictures (png).</summary>
    private static Bitmap PictureInFile(int size)
    {
        const int LengthAt = 8;
        const int StartAt = 12;

        var file = IconFile();
        var entryStart = EntryStarts(file).Single(start => file[start] == size);
        var length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(entryStart + LengthAt));
        var pictureStart = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(entryStart + StartAt));

        using var png = new MemoryStream(file, pictureStart, length);
        using var picture = new Bitmap(png);
        return picture.Clone(new Rectangle(0, 0, size, size), PixelFormat.Format32bppArgb);
    }

    private static byte[] IconFile()
    {
        using var resource = typeof(FlightGuideWindow).Assembly.GetManifestResourceStream(typeof(FlightGuideWindow), "FlightGuide.ico")!;
        using var copy = new MemoryStream();
        resource.CopyTo(copy);
        return copy.ToArray();
    }

    private static IEnumerable<int> EntryStarts(byte[] file)
    {
        var pictureCount = BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(PictureCountAt));
        return Enumerable.Range(0, pictureCount).Select(number => HeaderLength + number * EntryLength);
    }

    private static List<Color> Pixels(Bitmap picture) =>
        [.. from y in Enumerable.Range(0, picture.Height) from x in Enumerable.Range(0, picture.Width) select picture.GetPixel(x, y)];
}
