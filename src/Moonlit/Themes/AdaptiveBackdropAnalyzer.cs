using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonlit.Themes;

/// <summary>
/// Lightweight helper that samples visual backdrop luminance for Adaptive theme appearance.
/// </summary>
public static class AdaptiveBackdropAnalyzer
{
    private const double LightLuminanceThreshold = 0.62;

    /// <summary>
    /// Estimates whether the rendered visual is predominantly bright.
    /// Returns false (dark-optimized) on dark/unloaded/hardware-protected surfaces.
    /// </summary>
    public static bool IsVisualPredominantlyLight(Visual? targetVisual, double width, double height)
    {
        if (targetVisual is null || width <= 4 || height <= 4)
        {
            return false;
        }

        try
        {
            const int sampleW = 16;
            const int sampleH = 9;
            var rtb = new RenderTargetBitmap(sampleW, sampleH, 96, 96, PixelFormats.Pbgra32);

            var drawingVisual = new DrawingVisual();
            using (var dc = drawingVisual.RenderOpen())
            {
                var brush = new VisualBrush(targetVisual)
                {
                    Stretch = Stretch.Fill
                };
                dc.DrawRectangle(brush, null, new Rect(0, 0, sampleW, sampleH));
            }

            rtb.Render(drawingVisual);

            var pixels = new byte[sampleW * sampleH * 4];
            rtb.CopyPixels(pixels, sampleW * 4, 0);

            double totalLuminance = 0;
            int nonZeroSamples = 0;
            int count = sampleW * sampleH;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte b = pixels[i];
                byte g = pixels[i + 1];
                byte r = pixels[i + 2];

                if (r > 0 || g > 0 || b > 0)
                {
                    nonZeroSamples++;
                }

                // Relative sRGB luminance normalized to [0, 1]
                double lum = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
                totalLuminance += lum;
            }

            if (nonZeroSamples == 0)
            {
                return false;
            }

            double avgLuminance = totalLuminance / count;
            return avgLuminance >= LightLuminanceThreshold;
        }
        catch
        {
            return false;
        }
    }
}
