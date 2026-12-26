using System.Drawing;

namespace TapoBridge;

public static class PreviewLayout
{
    // Fit the whole image inside the available area, centered on both axes.
    public static Rectangle Fit(Size image, Size available, bool allowUpscale = true)
    {
        if (image.Width <= 0 || image.Height <= 0 ||
            available.Width <= 0 || available.Height <= 0)
        {
            return Rectangle.Empty;
        }

        double scale = Math.Min((double)available.Width / image.Width,
                                (double)available.Height / image.Height);
        if (!allowUpscale)
            scale = Math.Min(scale, 1);

        int width = Math.Clamp((int)Math.Round(image.Width * scale), 1, available.Width);
        int height = Math.Clamp((int)Math.Round(image.Height * scale), 1, available.Height);
        return new Rectangle((available.Width - width) / 2,
                             (available.Height - height) / 2, width, height);
    }
}
