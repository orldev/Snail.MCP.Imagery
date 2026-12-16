using SkiaSharp;
using Snail.Imagery.Server.Silhouettes;

namespace Snail.Imagery.Server.Tests.Silhouettes;

/// <summary>What of a picture the network that works by boxes is shown.</summary>
public sealed class BoxNetworksTests
{
    /// <summary>Shown the box and nothing else, the real network blurs its outline.</summary>
    [Fact]
    public void ViewOf_OneSmallBox_ShowsWhatIsAroundIt()
    {
        SKRect view = BoxNetworks.ViewOf([SKRect.Create(400, 400, 100, 50)], 1000, 1000);

        Assert.Equal(SKRect.Create(250, 325, 400, 200), view);
    }

    [Fact]
    public void ViewOf_ABoxAtTheEdge_StaysInThePicture()
    {
        SKRect view = BoxNetworks.ViewOf([SKRect.Create(0, 900, 100, 100)], 1000, 1000);

        Assert.Equal(new SKRect(0, 750, 250, 1000), view);
    }

    [Fact]
    public void ViewOf_BoxesFarApart_ShowsThemAllWithAMargin()
    {
        SKRect view = BoxNetworks.ViewOf([SKRect.Create(100, 400, 50, 50), SKRect.Create(850, 500, 50, 50)], 1000, 1000);

        Assert.Equal(new SKRect(20, 375, 980, 575), view);
    }
}
