using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GestionWifiC.Helpers;

public static class ImageHelper
{
    public static byte[] LoadAndCompressImage(string filePath, int maxDimension = 256, int jpegQuality = 82)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();

        double scale = Math.Min(1.0, Math.Min((double)maxDimension / bitmap.PixelWidth, (double)maxDimension / bitmap.PixelHeight));
        BitmapSource source = bitmap;
        if (scale < 1.0)
        {
            var transformed = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
            transformed.Freeze();
            source = transformed;
        }

        var encoder = new JpegBitmapEncoder { QualityLevel = jpegQuality };
        encoder.Frames.Add(BitmapFrame.Create(source));

        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }

    public static BitmapImage? BytesToImage(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0)
            return null;

        try
        {
            using var ms = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
