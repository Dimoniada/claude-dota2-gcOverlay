using System.Drawing;
using Forms = System.Windows.Forms;

namespace GcOverlay.App;

/// <summary>Draws the tray menu with the same dark colors as the app's windows (Themes/Theme.xaml).</summary>
internal sealed class DarkTrayMenuRenderer() : Forms.ToolStripProfessionalRenderer(new DarkColors())
{
    public static readonly Color Panel = ColorTranslator.FromHtml("#161b21");
    public static readonly Color Hover = ColorTranslator.FromHtml("#26303b");
    public static readonly Color Line = ColorTranslator.FromHtml("#3a4654");
    public static readonly Color Text = ColorTranslator.FromHtml("#e6edf3");

    /// <summary>Applies the dark look to a menu: colors, the app's font, no empty image column.</summary>
    public static void Apply(Forms.ContextMenuStrip menu)
    {
        menu.Renderer = new DarkTrayMenuRenderer();
        menu.BackColor = Panel;
        menu.ForeColor = Text;
        menu.ShowImageMargin = false;
        menu.Font = new Font("Segoe UI", 9.75f);
        menu.Padding = new Forms.Padding(0, 4, 0, 4);
        foreach (Forms.ToolStripItem item in menu.Items)
        {
            item.ForeColor = Text;
            item.Padding = new Forms.Padding(6, 3, 6, 3);
        }
    }

    /// <summary>Drawn by hand: the base renderer can fall back to Windows' light-blue highlight.</summary>
    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
    {
        using var brush = new SolidBrush(e.Item.Selected && e.Item.Enabled ? Hover : Panel);
        e.Graphics.FillRectangle(brush, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
    }

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
    {
        var y = e.Item.Height / 2;
        using var pen = new Pen(Line);
        e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
    }

    private sealed class DarkColors : Forms.ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Panel;

        public override Color MenuBorder => Line;

        public override Color MenuItemBorder => Hover;

        public override Color MenuItemSelected => Hover;

        public override Color MenuItemSelectedGradientBegin => Hover;

        public override Color MenuItemSelectedGradientEnd => Hover;

        public override Color MenuItemPressedGradientBegin => Hover;

        public override Color MenuItemPressedGradientEnd => Hover;

        public override Color ImageMarginGradientBegin => Panel;

        public override Color ImageMarginGradientMiddle => Panel;

        public override Color ImageMarginGradientEnd => Panel;

        public override Color SeparatorDark => Line;

        public override Color SeparatorLight => Panel;
    }
}
