using System;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace LensHH.App.ViewModels;

/// <summary>
/// Rasterize with Skia directly into an Avalonia bitmap's pixel buffer.
/// The analysis views used to draw into an SKBitmap, encode it as PNG and decode the PNG into
/// an Avalonia Bitmap. For the 3x layout raster that round trip alone cost 0.3-0.6 s per render.
/// </summary>
internal static class SkiaRaster
{
    public static Bitmap Render(int width, int height, Action<SKCanvas> draw)
    {
        var bmp = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
                                      PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = bmp.Lock())
        {
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var surface = SKSurface.Create(info, fb.Address, fb.RowBytes);
            draw(surface.Canvas);
            surface.Canvas.Flush();
        }
        return bmp;
    }
}
