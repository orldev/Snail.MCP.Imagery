using System.Globalization;

namespace Snail.Imagery.Server.Pictures;

/// <summary>What a file that came of work holds.</summary>
internal enum PictureKind
{
    /// <summary>The PNG that was asked for: a drawn or larger picture, or a thing on transparency.</summary>
    Original,

    /// <summary>A small JPEG of it.</summary>
    Preview,

    /// <summary>The grey PNG a thing was cut out by.</summary>
    Mask
}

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

            return number.ToString(CultureInfo.InvariantCulture) + ending;
        }
    }
}
