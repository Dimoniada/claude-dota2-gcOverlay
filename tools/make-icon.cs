// Draws src/GcOverlay.App/Assets/app.ico. Run: dotnet run tools/make-icon.cs -- <app.ico> <preview.png>
#:property TargetFramework=net10.0-windows
#:package System.Drawing.Common@11.0.1
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

Bitmap Draw(int s)
{
    var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.Clear(Color.Transparent);
    float k = s / 256f;
    PointF P(float x, float y) => new(x * k, y * k);
    var tri = new[] { P(46, 40), P(46, 216), P(222, 128) };

    // Gold rim: the triangle stroked with round joins gives GraphCapture's rounded corners.
    using (var rim = new Pen(Color.FromArgb(255, 201, 162, 39), 44 * k) { LineJoin = LineJoin.Round })
    using (var rimPath = new GraphicsPath())
    {
        rimPath.AddPolygon(tri);
        g.FillPath(new SolidBrush(Color.FromArgb(255, 201, 162, 39)), rimPath);
        g.DrawPath(rim, rimPath);
    }

    // Dark crimson body, slightly lighter towards the top-left, like Dota's red-black palette.
    using (var body = new GraphicsPath())
    {
        body.AddPolygon(tri);
        using var fill = new LinearGradientBrush(P(30, 30), P(230, 230), Color.FromArgb(255, 150, 28, 24), Color.FromArgb(255, 58, 8, 8));
        using var bodyPen = new Pen(fill, 20 * k) { LineJoin = LineJoin.Round };
        g.FillPath(fill, body);
        g.DrawPath(bodyPen, body);
    }

    // Glowing nodes: Dire red top-left, Radiant green bottom-left, bright gold on the right.
    void Node(float x, float y, float r, Color core)
    {
        using var glowPath = new GraphicsPath();
        glowPath.AddEllipse(x * k - r * 1.6f * k, y * k - r * 1.6f * k, r * 3.2f * k, r * 3.2f * k);
        using var glow = new PathGradientBrush(glowPath)
        {
            CenterColor = Color.FromArgb(200, core),
            SurroundColors = [Color.FromArgb(0, core)],
        };
        g.FillPath(glow, glowPath);
        using var dot = new SolidBrush(core);
        g.FillEllipse(dot, x * k - r * k, y * k - r * k, 2 * r * k, 2 * r * k);
        using var shine = new SolidBrush(Color.FromArgb(150, 255, 255, 255));
        g.FillEllipse(shine, (x - r * 0.45f) * k, (y - r * 0.55f) * k, r * 0.7f * k, r * 0.55f * k);
    }

    Node(78, 76, 19, Color.FromArgb(255, 232, 64, 52));
    Node(78, 180, 19, Color.FromArgb(255, 76, 200, 90));
    Node(170, 128, 19, Color.FromArgb(255, 255, 214, 92));
    return bmp;
}

var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
var pngs = new List<byte[]>();
foreach (var s in sizes)
{
    using var bmp = Draw(s);
    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    pngs.Add(ms.ToArray());
}

using (var ico = new BinaryWriter(File.Create(args[0])))
{
    ico.Write((short)0); ico.Write((short)1); ico.Write((short)sizes.Length);
    var offset = 6 + 16 * sizes.Length;
    for (var i = 0; i < sizes.Length; i++)
    {
        ico.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); ico.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
        ico.Write((byte)0); ico.Write((byte)0); ico.Write((short)1); ico.Write((short)32);
        ico.Write(pngs[i].Length); ico.Write(offset); offset += pngs[i].Length;
    }
    foreach (var p in pngs) ico.Write(p);
}

// Preview: 256 px on dark; 48, 32 and 16 px at real size on dark and light; 16 and 32 px enlarged 4x.
using var preview = new Bitmap(760, 300);
using (var g = Graphics.FromImage(preview))
{
    g.Clear(Color.FromArgb(255, 32, 36, 42));
    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 235, 235, 235)), 300, 150, 140, 150);
    g.InterpolationMode = InterpolationMode.NearestNeighbor;
    using var b256 = Draw(256);
    g.DrawImage(b256, 22, 22, 256, 256);
    var x = 310;
    foreach (var s in new[] { 48, 32, 16 })
    {
        using var b = Draw(s);
        g.DrawImage(b, x, 60, s, s);
        g.DrawImage(b, x, 200, s, s);
        x += s + 14;
    }
    using var b32 = Draw(32);
    g.DrawImage(b32, 460, 40, 128, 128);
    using var b16 = Draw(16);
    g.DrawImage(b16, 610, 40, 128, 128);
}
preview.Save(args[1], ImageFormat.Png);
Console.WriteLine("done");
