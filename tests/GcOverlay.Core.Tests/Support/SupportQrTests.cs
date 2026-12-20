using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace GcOverlay.Core.Tests.Support;

/// <summary>Keeps the ING QR image and the ING link file from drifting apart (design goal 4, support row).</summary>
public class SupportQrTests
{
    private static string Support(string name) => Path.Combine(AppContext.BaseDirectory, "support", name);

    [Fact]
    public void Qr_image_encodes_exactly_the_ing_link()
    {
        using var bitmap = new Bitmap(Support("support-qr-ing.jpg"));
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] pixels;
        try
        {
            pixels = new byte[Math.Abs(data.Stride) * bitmap.Height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        var source = new RGBLuminanceSource(pixels, bitmap.Width, bitmap.Height, RGBLuminanceSource.BitmapFormat.BGRA32);
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true };
        var result = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source)), hints);

        Assert.NotNull(result);
        Assert.Equal(File.ReadAllText(Support("support-link-ing.txt")).Trim(), result.Text);
    }
}
