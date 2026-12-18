using System.Globalization;

namespace Snail.Imagery.Server.Domain.Pictures;

/// <summary>How such files are named and answered with.</summary>
internal static class PictureKinds
{
    extension(PictureKind kind)
    {
        /// <summary>The media type of the file.</summary>
        public string MediaType => kind == PictureKind.Preview ? "image/jpeg" : "image/png";

        /// <summary>The name of the file with that number within its folder.</summary>
        public string NameOf(int number)
        {
            string ending = kind switch
            {
                PictureKind.Preview => ".jpg",
                PictureKind.Mask => ".mask.png",
                _ => ".png"
            };

            return string.Create(CultureInfo.InvariantCulture, $"{number}{ending}");
        }
    }
}
