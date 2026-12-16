using SkiaSharp;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Drawings;

/// <summary>The size of a drawing whose request may leave it out.</summary>
internal static class DrawingSize
{
    private const double UsualPixels = (double)DrawingLimits.UsualSide * DrawingLimits.UsualSide;

    /// <summary>The size <paramref name="request"/> asks for; what it leaves out keeps the shape of the first of <paramref name="photos"/>.</summary>
    public static SKSizeI Of(DrawingRequest request, IReadOnlyList<SourcePicture> photos)
    {
        if (photos.Count == 0)
            return new SKSizeI(request.Width ?? DrawingLimits.UsualSide, request.Height ?? DrawingLimits.UsualSide);

        double shape = (double)photos[0].Width / photos[0].Height;
        double width = request.Width ?? request.Height * shape ?? Math.Sqrt(UsualPixels * shape);
        double height = request.Height ?? width / shape;

        return new SKSizeI(Allowed(width), Allowed(height));
    }

    private static int Allowed(double side)
    {
        int stepped = (int)Math.Round(side / DrawingLimits.SideStep) * DrawingLimits.SideStep;

        return Math.Clamp(stepped, DrawingLimits.LeastSide, DrawingLimits.MostSide);
    }
}
