using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Application.Drawings;

/// <summary>The size of a drawing whose request may leave it out.</summary>
internal static class DrawingSize
{
    private const double DefaultPixels = (double)DrawingLimits.DefaultSide * DrawingLimits.DefaultSide;

    /// <summary>The size <paramref name="request"/> asks for; what it leaves out keeps the shape of the first of <paramref name="photos"/>.</summary>
    public static PictureSize Of(DrawingRequest request, IReadOnlyList<SourcePicture> photos)
    {
        if (photos.Count == 0)
            return new PictureSize(request.Width ?? DrawingLimits.DefaultSide, request.Height ?? DrawingLimits.DefaultSide);

        double shape = (double)photos[0].Width / photos[0].Height;
        double width = request.Width ?? request.Height * shape ?? Math.Sqrt(DefaultPixels * shape);
        double height = request.Height ?? width / shape;

        return new PictureSize(Allowed(width), Allowed(height));
    }

    private static int Allowed(double side)
    {
        int stepped = (int)Math.Round(side / DrawingLimits.SideStep) * DrawingLimits.SideStep;

        return Math.Clamp(stepped, DrawingLimits.MinSide, DrawingLimits.MaxSide);
    }
}
