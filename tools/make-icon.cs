// Recolors the owner's GraphCapture tray icon into the app icon. Shape, size (one 128x128 32-bit image), rim and
// transparency stay exactly as in the source; only the blue inside (-> shaded brown) and the three green dots
// (-> Dire red, Radiant green, gold) change.
// Run: dotnet run tools/make-icon.cs -- <GraphCapture TrayIcon.ico> <src/GcOverlay.App/Assets/app.ico> <preview.png>
#:property TargetFramework=net10.0-windows
#:package System.Drawing.Common@11.0.1
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

var bytes = File.ReadAllBytes(args[0]);
if (BitConverter.ToInt16(bytes, 4) != 1)
{
    throw new InvalidOperationException("Expected an icon with one image.");
}

var off = BitConverter.ToInt32(bytes, 6 + 12);
var header = BitConverter.ToInt32(bytes, off);
var w = BitConverter.ToInt32(bytes, off + 4);
var h = BitConverter.ToInt32(bytes, off + 8) / 2;
if (BitConverter.ToInt16(bytes, off + 14) != 32)
{
    throw new InvalidOperationException("Expected a 32-bit image.");
}

// The source's three solid colors: yellow rim, blue inside, green dots. Every pixel is a mix of them.
double[] rim = [204, 190, 0], body = [0, 116, 191], dot = [20, 201, 105];
var inverse = Invert3([[rim[0], body[0], dot[0]], [rim[1], body[1], dot[1]], [rim[2], body[2], dot[2]]]);

// New colors: brown shaded from top-left (lighter) to bottom-right (darker); dots by position.
double[] brownLight = [150, 28, 24], brownDark = [58, 8, 8];
(double X, double Y, double[] Color)[] dots =
[
    (35, 30, [232, 64, 52]),   // top-left: Dire red
    (35, 92, [76, 200, 90]),   // bottom-left: Radiant green
    (90, 62, [255, 214, 92]),  // right: gold
];

for (var y = 0; y < h; y++)
{
    for (var x = 0; x < w; x++)
    {
        var i = off + header + ((((h - 1 - y) * w) + x) * 4);
        if (bytes[i + 3] == 0)
        {
            continue;
        }

        double[] px = [bytes[i + 2], bytes[i + 1], bytes[i]];
        var weights = Multiply(inverse, px).Select(v => Math.Max(0, v)).ToArray();
        var sum = weights.Sum();
        if (sum <= 0)
        {
            continue;
        }

        var (a, b, c) = (weights[0] / sum, weights[1] / sum, weights[2] / sum);
        var shade = (x + y) / (2.0 * (w - 1));
        var nearest = dots.MinBy(d => ((d.X - x) * (d.X - x)) + ((d.Y - y) * (d.Y - y))).Color;
        for (var ch = 0; ch < 3; ch++)
        {
            var brown = brownLight[ch] + ((brownDark[ch] - brownLight[ch]) * shade);
            var value = (a * rim[ch]) + (b * brown) + (c * nearest[ch]);
            bytes[i + 2 - ch] = (byte)Math.Clamp(Math.Round(value), 0, 255);
        }
    }
}

File.WriteAllBytes(args[1], bytes);

// Preview: 128 px enlarged 2x, and 48/32/16 px as Windows scales it, on dark and light.
using var icon = new Icon(args[1], 128, 128);
using var source = icon.ToBitmap();
using var preview = new Bitmap(560, 280);
using (var g = Graphics.FromImage(preview))
{
    g.Clear(Color.FromArgb(255, 32, 36, 42));
    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 235, 235, 235)), 290, 140, 270, 140);
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.DrawImage(source, 12, 12, 256, 256);
    var px0 = 300;
    foreach (var s in new[] { 48, 32, 16 })
    {
        g.DrawImage(source, px0, 40, s, s);
        g.DrawImage(source, px0, 180, s, s);
        px0 += s + 24;
    }
}

preview.Save(args[2], ImageFormat.Png);
Console.WriteLine("done");

static double[][] Invert3(double[][] m)
{
    var det = (m[0][0] * ((m[1][1] * m[2][2]) - (m[1][2] * m[2][1])))
            - (m[0][1] * ((m[1][0] * m[2][2]) - (m[1][2] * m[2][0])))
            + (m[0][2] * ((m[1][0] * m[2][1]) - (m[1][1] * m[2][0])));
    double C(int r, int c)
    {
        int r0 = (r + 1) % 3, r1 = (r + 2) % 3, c0 = (c + 1) % 3, c1 = (c + 2) % 3;
        return (m[r0][c0] * m[r1][c1]) - (m[r0][c1] * m[r1][c0]);
    }

    return [[C(0, 0) / det, C(1, 0) / det, C(2, 0) / det], [C(0, 1) / det, C(1, 1) / det, C(2, 1) / det], [C(0, 2) / det, C(1, 2) / det, C(2, 2) / det]];
}

static double[] Multiply(double[][] m, double[] v) =>
    [(m[0][0] * v[0]) + (m[0][1] * v[1]) + (m[0][2] * v[2]), (m[1][0] * v[0]) + (m[1][1] * v[1]) + (m[1][2] * v[2]), (m[2][0] * v[0]) + (m[2][1] * v[1]) + (m[2][2] * v[2])];
