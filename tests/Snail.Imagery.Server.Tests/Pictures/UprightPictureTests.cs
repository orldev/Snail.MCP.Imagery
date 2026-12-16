using SkiaSharp;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Domain.Pictures;

namespace Snail.Imagery.Server.Tests.Pictures;

/// <summary>A photo a phone stored lying is cut the way people see it.</summary>
public sealed class UprightPictureTests : IDisposable
{
    private readonly ServerFolder _folder = new(hasModel: false);

    public void Dispose() => _folder.Dispose();

    /// <summary>The picture is stored 64 by 32 with its dark corner at the top left; each origin says where that corner belongs.</summary>
    [Theory]
    [InlineData(1, 64, 32, 4, 4)]
    [InlineData(2, 64, 32, 59, 4)]
    [InlineData(3, 64, 32, 59, 27)]
    [InlineData(4, 64, 32, 4, 27)]
    [InlineData(5, 32, 64, 4, 4)]
    [InlineData(6, 32, 64, 27, 4)]
    [InlineData(7, 32, 64, 27, 59)]
    [InlineData(8, 32, 64, 4, 59)]
    public void Read_WithAnOrigin_TurnsThePicture(int origin, int width, int height, int x, int y)
    {
        string file = WritePhoto(origin);

        using SKBitmap picture = UprightPicture.Read(file)!;
        SourcePicture source = SourceFile.Read(file)!;

        Assert.Equal((width, height), (picture.Width, picture.Height));
        Assert.Equal((width, height), (source.Width, source.Height));
        Assert.InRange(picture.GetPixel(x, y).Red, 0, 60);
        Assert.InRange(picture.GetPixel(width - 1 - x, height - 1 - y).Red, 200, 255);
    }

    [Fact]
    public void Read_AFileThatIsNotAPicture_IsNull()
    {
        string file = Path.Combine(_folder.Root, "page.html");
        File.WriteAllText(file, "<html>");

        Assert.Null(UprightPicture.Read(file));
        Assert.Null(SourceFile.Read(file));
    }

    /// <summary>A JPEG with the few bytes of EXIF that say how to turn it, put in behind its first marker.</summary>
    private string WritePhoto(int origin)
    {
        using SKBitmap bitmap = SKBitmap.Decode(_folder.WriteScene("stored.png", 64, 32, new SKRectI(0, 0, 16, 16)));
        using SKData jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, .. "Exif"u8, 0x00, 0x00,
            .. "MM"u8, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01, 0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, (byte)origin, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];
        string file = Path.Combine(_folder.Root, "photo.jpg");
        byte[] bytes = jpeg.ToArray();

        File.WriteAllBytes(file, [.. bytes[..2], .. exif, .. bytes[2..]]);

        return file;
    }
}
