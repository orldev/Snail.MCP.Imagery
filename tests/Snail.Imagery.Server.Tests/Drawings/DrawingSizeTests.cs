using Snail.Imagery.Server.Application.Drawings;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Drawings;

/// <summary>The size of a drawing whose request leaves it out, or half of it.</summary>
public sealed class DrawingSizeTests
{
    [Theory]
    [InlineData(null, null, 1024, 1024)]
    [InlineData(640, null, 640, 1024)]
    [InlineData(640, 256, 640, 256)]
    public void Of_WithoutPhotos_IsTheUsualSideWhereNoneIsGiven(int? width, int? height, int expectedWidth, int expectedHeight) =>
        Assert.Equal((expectedWidth, expectedHeight), SizeOf(width, height));

    [Theory]
    [InlineData(4032, 3024, null, null, 1184, 880)]
    [InlineData(3024, 4032, null, null, 880, 1184)]
    [InlineData(4032, 3024, 1600, null, 1600, 1200)]
    [InlineData(4032, 3024, null, 768, 1024, 768)]
    [InlineData(4032, 3024, 512, 512, 512, 512)]
    [InlineData(6000, 100, null, null, 2048, 256)]
    [InlineData(100, 6000, null, null, 256, 2048)]
    public void Of_WithAPhoto_KeepsItsShapeWhereNothingElseIsAsked(int photoWidth, int photoHeight, int? width, int? height, int expectedWidth, int expectedHeight) =>
        Assert.Equal((expectedWidth, expectedHeight), SizeOf(width, height, new SourcePicture(photoWidth, photoHeight, "h")));

    private static (int Width, int Height) SizeOf(int? width, int? height, params SourcePicture[] photos)
    {
        PictureSize size = DrawingSize.Of(new DrawingRequest { Prompt = "a", Width = width, Height = height }, photos);

        return (size.Width, size.Height);
    }
}
