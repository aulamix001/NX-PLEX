using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NxPlex;

internal sealed partial class LauncherWindow
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendWindowMessage(IntPtr window, uint message, IntPtr parameter, IntPtr data);

    private void DragWindow(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || Preferences.TitleBar)
            return;
        ReleaseCapture();
        SendWindowMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
    }

    private void UpdateWindowContour()
    {
        var previous = Region;
        if (Preferences.TitleBar || WindowState != FormWindowState.Normal || Width <= 20 || Height <= 20)
            Region = null;
        else
        {
            using var curve = Rounded(new Rectangle(Point.Empty, Size), 18);
            Region = new Region(curve);
        }
        previous?.Dispose();
    }

    private sealed class ChromeBand : TableLayoutPanel
    {
        public bool Sidebar { get; init; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
                return;
            using var shade = new LinearGradientBrush(ClientRectangle,
                Color.FromArgb(37, 37, 40), Sidebar ? Color.FromArgb(17, 17, 22) : Color.FromArgb(27, 27, 30),
                LinearGradientMode.Vertical);
            e.Graphics.FillRectangle(shade, ClientRectangle);
            using var border = new Pen(Color.FromArgb(12, 12, 15));
            if (Sidebar)
                e.Graphics.DrawLine(border, Width - 1, 0, Width - 1, Height);
            else
                e.Graphics.DrawLine(border, 0, Height - 1, Width, Height - 1);
        }
    }

    private sealed class SegmentBand : FlowLayoutPanel
    {
        public SegmentBand()
        {
            WrapContents = false;
            Padding = new Padding(4, 3, 4, 3);
            BackColor = Chrome;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (Width <= 44 || Height <= 44)
                return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var outline = Rounded(new Rectangle(1, 1, Width - 3, Height - 3), 44);
            using var fill = new SolidBrush(Field);
            using var border = new Pen(Color.FromArgb(12, 12, 12), 2);
            e.Graphics.FillPath(fill, outline);
            e.Graphics.DrawPath(border, outline);
        }
    }

    private sealed class SearchSurface : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (Width < 24 || Height < 24)
                return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = Rounded(new Rectangle(1, 1, Width - 3, Height - 3), 22);
            using var fill = new SolidBrush(Field);
            using var rim = new Pen(Color.FromArgb(11, 11, 13), 2);
            using var icon = new Pen(Muted, 2);
            e.Graphics.FillPath(fill, shape);
            e.Graphics.DrawPath(rim, shape);
            var y = Height / 2 - 9;
            e.Graphics.DrawEllipse(icon, 16, y, 14, 14);
            e.Graphics.DrawLine(icon, 28, y + 12, 34, y + 18);
        }
    }

    private static Button IconCommand(string icon, string name, Action action)
    {
        var button = Command("", action);
        button.AccessibleName = name;
        button.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TranslateTransform(button.Width / 2F - 10, button.Height / 2F - 10);
            using var pen = new Pen(Ink, 1.6F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            switch (icon)
            {
                case "window":
                    e.Graphics.DrawRectangle(pen, 2, 4, 16, 12);
                    e.Graphics.DrawLine(pen, 2, 8, 18, 8);
                    break;
                case "reset":
                    e.Graphics.DrawArc(pen, 4, 4, 12, 12, 40, 278);
                    e.Graphics.DrawLine(pen, 1, 6, 4, 10);
                    e.Graphics.DrawLine(pen, 4, 10, 8, 7);
                    break;
                default:
                    e.Graphics.DrawEllipse(pen, 4, 4, 12, 12);
                    e.Graphics.DrawEllipse(pen, 8, 8, 4, 4);
                    for (var i = 0; i < 8; i++)
                    {
                        var angle = i * Math.PI / 4;
                        e.Graphics.DrawLine(pen, PointOnGear(angle, 6), PointOnGear(angle, 9));
                    }
                    break;
            }
        };
        return button;
    }

    private static PointF PointOnGear(double angle, int radius) =>
        new(10 + (float)Math.Cos(angle) * radius, 10 + (float)Math.Sin(angle) * radius);

    private static Control RuledHeading(string caption)
    {
        var row = new Panel { Width = 218, Height = 25, Margin = new Padding(0) };
        row.Paint += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, caption, row.Font, new Point(4, 3), Muted,
                TextFormatFlags.NoPadding);
            var width = TextRenderer.MeasureText(caption, row.Font).Width;
            using var stroke = new Pen(Color.FromArgb(12, 12, 14));
            e.Graphics.DrawLine(stroke, width + 12, 11, row.Width - 11, 11);
        };
        return row;
    }

    private Control BuildManufacturerSection()
    {
        var panel = Grid(1, 4);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(RuledHeading("FABRICANTE"), 0, 0);
        var order = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
        var name = Command("Nome", () => { sortManufacturersByCount = false; RedrawManufacturers(); }, 67);
        var count = Command("Quantidade", () => { sortManufacturersByCount = true; RedrawManufacturers(); }, 96);
        void StyleOrder()
        {
            name.BackColor = sortManufacturersByCount ? Field : Ink;
            name.ForeColor = sortManufacturersByCount ? Ink : Field;
            count.BackColor = sortManufacturersByCount ? Ink : Field;
            count.ForeColor = sortManufacturersByCount ? Field : Ink;
        }
        foreach (var button in new[] { name, count })
        {
            button.Height = 26;
            button.Margin = new Padding(2, 1, 2, 1);
            button.Click += (_, _) => StyleOrder();
            order.Controls.Add(button);
        }
        StyleOrder();
        panel.Controls.Add(order, 0, 1);
        manufacturerSearch.Dock = DockStyle.Fill;
        manufacturerSearch.Margin = new Padding(2, 2, 9, 3);
        manufacturerSearch.BackColor = Field;
        manufacturerSearch.ForeColor = Ink;
        manufacturerSearch.PlaceholderText = "Buscar fabricantes";
        manufacturerSearch.AccessibleName = "Buscar fabricantes";
        manufacturerSearch.TextChanged += (_, _) => RedrawManufacturers();
        panel.Controls.Add(manufacturerSearch, 0, 2);
        manufacturers.Dock = DockStyle.Fill;
        manufacturers.FlowDirection = FlowDirection.TopDown;
        manufacturers.WrapContents = false;
        manufacturers.AutoScroll = true;
        panel.Controls.Add(manufacturers, 0, 3);
        return panel;
    }

    private void RedrawManufacturers()
    {
        var query = manufacturerSearch.Text.Trim();
        var groups = InSection().Where(plugin => category is null || plugin.Category == category)
            .GroupBy(plugin => plugin.Manufacturer, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Name: group.Key, Count: group.Count()))
            .Where(group => group.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        var ordered = sortManufacturersByCount
            ? groups.OrderByDescending(group => group.Count).ThenBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase)
            : groups.OrderBy(group => group.Name, StringComparer.CurrentCultureIgnoreCase);
        manufacturers.SuspendLayout();
        try
        {
            Clear(manufacturers);
            foreach (var group in ordered)
                manufacturers.Controls.Add(new SidebarItem(group.Name, group.Count, null, group.Name == manufacturer, () =>
                {
                    manufacturer = group.Name == manufacturer ? null : group.Name;
                    Redraw();
                }, MakeBadge(group.Name)));
        }
        finally { manufacturers.ResumeLayout(); }
    }

    private static string MakeBadge(string name) => name.Length <= 2 ? name.ToUpperInvariant() : name[..2].ToUpperInvariant();

    private void ResetFilters()
    {
        origin = "Todos";
        manufacturer = null;
        category = null;
        search.Clear();
        manufacturerSearch.Clear();
        Redraw();
    }

    private static Color CategoryColor(string category) => category switch
    {
        "Bass" => Color.FromArgb(140, 181, 106),
        "Channel Strip" => Color.FromArgb(99, 184, 196),
        "Dynamics" => Color.FromArgb(236, 156, 106),
        "EQ" => Color.FromArgb(111, 192, 125),
        "Utility" => Color.FromArgb(152, 162, 172),
        "Drive" => Color.FromArgb(236, 132, 131),
        "Filter" => Color.FromArgb(102, 181, 171),
        _ => Color.FromArgb(171, 150, 203)
    };

    private sealed class SidebarItem : Button
    {
        private readonly string caption;
        private readonly int count;
        private readonly Color? accent;
        private readonly bool selected;
        private readonly string? badge;

        public SidebarItem(string caption, int count, Color? accent, bool selected, Action select, string? badge = null)
        {
            this.caption = caption;
            this.count = count;
            this.accent = accent;
            this.selected = selected;
            this.badge = badge;
            AccessibleName = $"{caption}, {count} plug-ins";
            Size = new Size(216, 34);
            Margin = new Padding(0, 1, 0, 1);
            FlatStyle = FlatStyle.Flat;
            ForeColor = Muted;
            Click += (_, _) => select();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? Chrome);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var hover = ClientRectangle.Contains(PointToClient(MousePosition));
            if (selected || hover || Focused)
            {
                using var shape = Rounded(new Rectangle(1, 1, Width - 3, Height - 3), 16);
                using var gradient = new LinearGradientBrush(ClientRectangle,
                    Color.FromArgb(53, 53, 57), Color.FromArgb(32, 32, 36), LinearGradientMode.Vertical);
                using var outline = new Pen(Color.FromArgb(74, 74, 79));
                e.Graphics.FillPath(gradient, shape);
                e.Graphics.DrawPath(outline, shape);
            }
            if (badge is not null)
            {
                using var rectangle = Rounded(new Rectangle(8, 7, 20, 20), 7);
                using var background = new SolidBrush(Raised);
                e.Graphics.FillPath(background, rectangle);
                using var face = new Font(Font.FontFamily, 7F, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics, badge, face, new Rectangle(8, 7, 20, 20), Ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else if (accent is { } tint)
            {
                using var stroke = new Pen(tint, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                if (caption == "EQ")
                {
                    e.Graphics.DrawLines(stroke, new[] { new Point(9, 16), new Point(14, 12), new Point(19, 16) });
                    e.Graphics.DrawLine(stroke, 9, 20, 19, 20);
                }
                else if (caption == "Dynamics" || caption == "Channel Strip")
                {
                    e.Graphics.DrawLine(stroke, 9, 12, 19, 12);
                    e.Graphics.DrawLine(stroke, 11, 17, 17, 17);
                    e.Graphics.DrawLine(stroke, 9, 22, 19, 22);
                }
                else
                {
                    e.Graphics.DrawArc(stroke, 9, 11, 10, 10, 30, 275);
                }
            }
            var rules = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics, caption, Font, new Rectangle(32, 0, Width - 66, Height),
                selected ? Ink : Muted, rules);
            TextRenderer.DrawText(e.Graphics, count.ToString(), Font, new Rectangle(Width - 35, 0, 30, Height),
                Muted, rules | TextFormatFlags.Right);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
