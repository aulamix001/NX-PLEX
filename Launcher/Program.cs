using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using System.Text;

namespace NxPlex;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherWindow());
    }
}

internal sealed class LauncherWindow : Form
{
    private static readonly Color Canvas = Color.FromArgb(17, 17, 21);
    private static readonly Color Chrome = Color.FromArgb(29, 29, 33);
    private static readonly Color Field = Color.FromArgb(22, 22, 26);
    private static readonly Color Raised = Color.FromArgb(39, 39, 44);
    private static readonly Color Rule = Color.FromArgb(55, 55, 63);
    private static readonly Color Ink = Color.FromArgb(236, 235, 237);
    private static readonly Color Muted = Color.FromArgb(174, 174, 179);
    private static readonly Color Green = Color.FromArgb(92, 225, 148);
    private static readonly Color Amber = Color.FromArgb(244, 196, 116);
    private static readonly Color[] TilePalette =
    [
        Color.FromArgb(85, 34, 52), Color.FromArgb(33, 39, 81), Color.FromArgb(63, 83, 36),
        Color.FromArgb(79, 48, 30), Color.FromArgb(35, 76, 80), Color.FromArgb(58, 35, 78),
        Color.FromArgb(51, 76, 47), Color.FromArgb(72, 63, 34)
    ];

    private readonly ReaperConnection reaper = new();
    private readonly CatalogFavorites favorites = new();
    private readonly System.Windows.Forms.Timer poll = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer searchDelay = new() { Interval = 180 };
    private readonly ToolTip tips = new();
    private readonly TextBox search = new();
    private readonly Label connection = new();
    private readonly Label summary = new();
    private readonly Label footer = new();
    private readonly FlowLayoutPanel categories = new();
    private readonly FlowLayoutPanel gallery = new();
    private readonly Dictionary<CatalogSection, Button> sectionButtons = new();
    private readonly Dictionary<string, Button> originButtons = new();
    private readonly Button shelfMode;
    private readonly Button gridMode;
    private CatalogPlugin[] plugins = [];
    private CatalogSection section = CatalogSection.Effects;
    private string origin = "Nativos";
    private string? category;
    private string? result;
    private string? requestedTitle;
    private int ticks;
    private bool connected;
    private bool grouped = true;

    public LauncherWindow()
    {
        Text = "NX-PLEX";
        ClientSize = new Size(1380, 885);
        MinimumSize = new Size(900, 565);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        BackColor = Canvas;
        ForeColor = Ink;
        KeyPreview = true;

        var shell = Grid(1, 5);
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

        var top = Grid(7, 1);
        top.BackColor = Chrome;
        top.Padding = new Padding(12, 10, 14, 10);
        foreach (var width in new[] { 60, 320, 0, 120, 115, 120, 92 })
            top.ColumnStyles.Add(width == 0 ? new ColumnStyle(SizeType.Percent, 100)
                : new ColumnStyle(SizeType.Absolute, width));
        var logo = new LogoSurface { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "NX-PLEX" };
        top.Controls.Add(logo, 0, 0);

        var searchSurface = new Panel
        {
            Dock = DockStyle.Fill, BackColor = Field, BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 6, 0, 6), Padding = new Padding(14, 8, 10, 4)
        };
        search.Dock = DockStyle.Fill;
        search.BorderStyle = BorderStyle.None;
        search.BackColor = Field;
        search.ForeColor = Ink;
        search.Font = new Font(Font.FontFamily, 16F);
        search.PlaceholderText = "buscar";
        search.AccessibleName = "Buscar plug-ins";
        search.TextChanged += (_, _) => { searchDelay.Stop(); searchDelay.Start(); };
        searchSurface.Controls.Add(search);
        top.Controls.Add(searchSurface, 1, 0);

        connection.Dock = DockStyle.Fill;
        connection.AutoEllipsis = true;
        connection.TextAlign = ContentAlignment.MiddleLeft;
        connection.Margin = new Padding(16, 0, 8, 0);
        top.Controls.Add(connection, 2, 0);
        top.Controls.Add(Command("Biblioteca", () => OpenSection(CatalogSection.Effects)), 3, 0);
        top.Controls.Add(Command("Mapa", () => { grouped = true; OpenSection(CatalogSection.Effects); }), 4, 0);
        top.Controls.Add(Command("Conectar", ShowConnection), 5, 0);
        top.Controls.Add(Command("Ocultar", () => WindowState = FormWindowState.Minimized), 6, 0);
        shell.Controls.Add(top, 0, 0);

        var filters = Grid(3, 1);
        filters.BackColor = Chrome;
        filters.Padding = new Padding(20, 12, 20, 12);
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 361));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));

        var kinds = Bar();
        foreach (var item in new[]
        {
            (CatalogSection.Effects, "Efeitos", 94), (CatalogSection.Instruments, "Instrumentos", 132),
            (CatalogSection.Midi, "MIDI FX", 91)
        })
        {
            var button = Command(item.Item2, () => OpenSection(item.Item1), item.Item3);
            sectionButtons.Add(item.Item1, button);
            kinds.Controls.Add(button);
        }
        filters.Controls.Add(kinds, 0, 0);

        var origins = Bar();
        var source = new Label { Text = "ORIGEM", AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 16, 10, 0) };
        origins.Controls.Add(source);
        foreach (var item in new[] { "Todos", "Plugins", "Nativos" })
        {
            var choice = item;
            var button = Command(item, () => { origin = choice; Redraw(); }, 73);
            originButtons.Add(item, button);
            origins.Controls.Add(button);
        }
        filters.Controls.Add(origins, 1, 0);
        var views = Bar();
        shelfMode = Command("▤", () => SetLayout(true), 41);
        gridMode = Command("▦", () => SetLayout(false), 41);
        shelfMode.AccessibleName = "Prateleiras por categoria";
        gridMode.AccessibleName = "Grade de plug-ins";
        tips.SetToolTip(shelfMode, shelfMode.AccessibleName);
        tips.SetToolTip(gridMode, gridMode.AccessibleName);
        views.Controls.AddRange([shelfMode, gridMode]);
        filters.Controls.Add(views, 2, 0);
        shell.Controls.Add(filters, 0, 1);

        var body = Grid(2, 1);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 254));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var side = Grid(1, 3);
        side.BackColor = Chrome;
        side.Padding = new Padding(16, 14, 8, 12);
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 75));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        var shortcuts = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        shortcuts.Controls.Add(new Label { Text = "SEUS", ForeColor = Muted, AutoSize = true });
        shortcuts.Controls.Add(Command("Favoritos", () => OpenSection(CatalogSection.Favorites), 194));
        side.Controls.Add(shortcuts, 0, 0);
        categories.Dock = DockStyle.Fill;
        categories.FlowDirection = FlowDirection.TopDown;
        categories.WrapContents = false;
        categories.AutoScroll = true;
        side.Controls.Add(categories, 0, 1);
        side.Controls.Add(Command("Conectar REAPER", ShowConnection), 0, 2);
        body.Controls.Add(side, 0, 0);

        gallery.Dock = DockStyle.Fill;
        gallery.AutoScroll = true;
        gallery.Padding = new Padding(22, 14, 16, 14);
        gallery.BackColor = Canvas;
        gallery.Margin = Padding.Empty;
        gallery.Resize += (_, _) => SizeShelves();
        body.Controls.Add(gallery, 1, 0);
        shell.Controls.Add(body, 0, 2);

        ConfigureStatus(summary, Chrome, Muted);
        ConfigureStatus(footer, Color.FromArgb(19, 36, 32), Green);
        shell.Controls.Add(summary, 0, 3);
        shell.Controls.Add(footer, 0, 4);
        Controls.Add(shell);

        searchDelay.Tick += (_, _) => { searchDelay.Stop(); RedrawGallery(); };
        poll.Tick += (_, _) => RefreshHost();
        poll.Start();
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                search.Focus();
                search.SelectAll();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.Alt && e.KeyCode == Keys.D)
            {
                WindowState = FormWindowState.Minimized;
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };

        ReadCatalog();
        RefreshHost();
        Redraw();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            poll.Dispose();
            searchDelay.Dispose();
            tips.Dispose();
        }
        base.Dispose(disposing);
    }

    private static TableLayoutPanel Grid(int columns, int rows) => new()
    {
        Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, Margin = Padding.Empty
    };

    private static FlowLayoutPanel Bar() => new()
    {
        Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, Padding = new Padding(0, 6, 0, 0)
    };

    private static Button Command(string caption, Action run, int width = 0)
    {
        var button = new Button
        {
            Text = caption, ForeColor = Ink, BackColor = Field, FlatStyle = FlatStyle.Flat,
            Dock = width == 0 ? DockStyle.Fill : DockStyle.None,
            Size = new Size(width, 39), Margin = new Padding(4, 2, 4, 3), UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Rule;
        button.FlatAppearance.MouseOverBackColor = Raised;
        button.Click += (_, _) => run();
        button.Resize += (_, _) =>
        {
            if (button.Width < 16 || button.Height < 16)
                return;
            using var corners = Rounded(new Rectangle(Point.Empty, button.Size), 14);
            var old = button.Region;
            button.Region = new Region(corners);
            old?.Dispose();
        };
        return button;
    }

    private static void ConfigureStatus(Label label, Color background, Color foreground)
    {
        label.Dock = DockStyle.Fill;
        label.Margin = Padding.Empty;
        label.Padding = new Padding(14, 0, 12, 0);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.AutoEllipsis = true;
        label.BackColor = background;
        label.ForeColor = foreground;
    }

    private void SetLayout(bool useShelves)
    {
        grouped = useShelves;
        Redraw();
    }

    private void OpenSection(CatalogSection value)
    {
        section = value;
        category = null;
        if (section == CatalogSection.Favorites)
            origin = "Todos";
        Redraw();
    }

    private bool MatchesOrigin(CatalogPlugin plugin) => origin switch
    {
        "Nativos" => plugin.Format == PluginFormat.Jsfx || plugin.Name.EndsWith(" (Cockos)", StringComparison.OrdinalIgnoreCase),
        "Plugins" => plugin.Format != PluginFormat.Jsfx && !plugin.Name.EndsWith(" (Cockos)", StringComparison.OrdinalIgnoreCase),
        _ => true
    };

    private IEnumerable<CatalogPlugin> InSection() => plugins.Where(MatchesOrigin).Where(plugin =>
        section == CatalogSection.Favorites ? favorites.Contains(plugin.Name) : plugin.Section == section);

    private void Redraw()
    {
        foreach (var (key, button) in sectionButtons)
        {
            button.BackColor = key == section ? Color.FromArgb(225, 224, 221) : Field;
            button.ForeColor = key == section ? Field : Ink;
            button.FlatAppearance.MouseOverBackColor = key == section ? Color.WhiteSmoke : Raised;
        }
        foreach (var (key, button) in originButtons)
            button.BackColor = key == origin ? Raised : Field;
        shelfMode.BackColor = grouped ? Raised : Field;
        gridMode.BackColor = grouped ? Field : Raised;

        categories.SuspendLayout();
        try
        {
            Clear(categories);
            categories.Controls.Add(new Label { Text = "CATEGORIA", ForeColor = Muted, AutoSize = true });
            var counts = InSection().GroupBy(plugin => plugin.Category)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            AddCategory("Todas", null, counts.Values.Sum());
            foreach (var name in CatalogPlugin.Categories.Skip(1))
                if (counts.TryGetValue(name, out var count))
                    AddCategory(name, name, count);
        }
        finally { categories.ResumeLayout(); }
        RedrawGallery();
    }

    private void AddCategory(string label, string? filter, int count)
    {
        var button = Command($"{label}   {count}", () => { category = filter; Redraw(); }, 207);
        button.AccessibleName = $"{label}, {count} plug-ins";
        button.BackColor = category == filter ? Raised : Chrome;
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.Height = 34;
        button.FlatAppearance.BorderSize = 0;
        button.Margin = new Padding(0, 1, 0, 1);
        categories.Controls.Add(button);
    }

    private void RedrawGallery()
    {
        var query = search.Text.Trim();
        var items = InSection().Where(plugin => category is null || plugin.Category == category)
            .Where(plugin => plugin.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(plugin => plugin.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        gallery.SuspendLayout();
        try
        {
            Clear(gallery);
            gallery.AutoScrollPosition = Point.Empty;
            if (items.Length == 0)
            {
                var message = !connected && plugins.Length == 0 ? "Execute a ponte no REAPER para carregar sua biblioteca."
                    : section == CatalogSection.Favorites && query.Length == 0 ? "Use o menu de contexto para guardar um plug-in nos favoritos."
                    : "Nenhum plug-in encontrado para os filtros atuais.";
                gallery.Controls.Add(new Label { Text = message, AutoSize = true, ForeColor = Muted, Margin = new Padding(12) });
            }
            else if (grouped && category is null && query.Length == 0 && section != CatalogSection.Favorites)
            {
                var byCategory = items.GroupBy(plugin => plugin.Category).ToDictionary(group => group.Key, StringComparer.Ordinal);
                foreach (var name in CatalogPlugin.Categories.Skip(1))
                    if (byCategory.TryGetValue(name, out var group))
                        AddShelf(name, group.ToArray());
            }
            else
            {
                foreach (var plugin in items)
                    gallery.Controls.Add(MakeTile(plugin, showTitle: true));
            }
            SizeShelves();
        }
        finally { gallery.ResumeLayout(); }
        summary.Text = items.Length == 1 ? "1 plug-in na visualização" : $"{items.Length} plug-ins na visualização";
    }

    private void AddShelf(string name, CatalogPlugin[] entries)
    {
        var shelf = Grid(2, 1);
        shelf.Dock = DockStyle.None;
        shelf.Tag = name;
        shelf.Height = 150;
        shelf.Margin = new Padding(0, 0, 16, 16);
        shelf.BackColor = Field;
        shelf.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
        shelf.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = Command($"{name}{Environment.NewLine}{entries.Length}", () => { category = name; Redraw(); });
        title.AccessibleName = $"Ver {entries.Length} plug-ins em {name}";
        title.TextAlign = ContentAlignment.TopLeft;
        title.Font = new Font(Font, FontStyle.Bold);
        title.Padding = new Padding(10, 12, 0, 0);
        title.Margin = Padding.Empty;
        title.BackColor = Chrome;
        title.FlatAppearance.BorderSize = 0;
        shelf.Controls.Add(title, 0, 0);

        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true,
            Padding = new Padding(8, 6, 0, 0), Margin = Padding.Empty
        };
        foreach (var plugin in entries.Take(6))
            row.Controls.Add(MakeTile(plugin, showTitle: false));
        shelf.Controls.Add(row, 1, 0);
        gallery.Controls.Add(shelf);
    }

    private void SizeShelves()
    {
        var available = Math.Max(290, gallery.ClientSize.Width - gallery.Padding.Horizontal - 20);
        var columns = available >= 820 ? 2 : 1;
        var width = (available - columns * 16) / columns;
        foreach (Control child in gallery.Controls)
            if (child is TableLayoutPanel { Tag: string } shelf && shelf.Width != width)
                shelf.Width = width;
    }

    private Control MakeTile(CatalogPlugin plugin, bool showTitle)
    {
        var panel = new Panel { Size = new Size(130, showTitle ? 118 : 86), Margin = new Padding(0, 0, 16, 12) };
        var card = new PluginCard(plugin, TryLoadArtwork(plugin.Name), TilePalette[ThemeIndex(plugin.Name)])
        {
            Size = new Size(130, 82),
            AccessibleName = plugin.Title
        };
        card.Click += (_, _) => InsertEffect(plugin);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Associar captura…", null, (_, _) => AssignArtwork(plugin));
        menu.Items.Add(favorites.Contains(plugin.Name) ? "Remover dos favoritos" : "Adicionar aos favoritos", null,
            (_, _) => RunLocal(() => { favorites.Toggle(plugin.Name); Redraw(); }));
        card.ContextMenuStrip = menu;
        card.Disposed += (_, _) => menu.Dispose();
        tips.SetToolTip(card, plugin.Name);
        panel.Controls.Add(card);
        if (showTitle)
        {
            var title = new Label
            {
                Text = plugin.Title, Size = new Size(130, 28), Location = new Point(0, 84),
                TextAlign = ContentAlignment.TopCenter, AutoEllipsis = true, ForeColor = Ink
            };
            title.Click += (_, _) => InsertEffect(plugin);
            tips.SetToolTip(title, plugin.Name);
            panel.Controls.Add(title);
        }
        return panel;
    }

    private static int ThemeIndex(string name) => SHA256.HashData(Encoding.UTF8.GetBytes(name))[0] % TilePalette.Length;

    private static string ArtworkPath(string name)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NX-PLEX", "Imagens", key + ".png");
    }

    private static Image? TryLoadArtwork(string name)
    {
        var path = ArtworkPath(name);
        if (!File.Exists(path))
            return null;
        try
        {
            using var source = Image.FromFile(path);
            return new Bitmap(source);
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException
            or System.Runtime.InteropServices.ExternalException) { return null; }
    }

    private void AssignArtwork(CatalogPlugin plugin)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Escolher imagem do plug-in",
            Filter = "Imagens (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        RunLocal(() =>
        {
            var path = ArtworkPath(plugin.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var thumbnail = new Bitmap(260, 164);
            using (var source = Image.FromFile(dialog.FileName))
            using (var graphics = Graphics.FromImage(thumbnail))
            {
                graphics.Clear(Field);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, Fit(source.Size, new Rectangle(Point.Empty, thumbnail.Size)));
            }
            thumbnail.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            RedrawGallery();
        });
    }

    private void InsertEffect(CatalogPlugin plugin)
    {
        if (reaper.IsPending)
            return;
        if (!connected)
        {
            ShowConnection();
            return;
        }
        try
        {
            reaper.RequestInsert(plugin.Name);
            result = null;
            requestedTitle = plugin.Title;
        }
        catch (IOException) { result = "access_denied"; }
        catch (UnauthorizedAccessException) { result = "access_denied"; }
        RefreshHost();
    }

    private void RefreshHost()
    {
        result = reaper.ReadResult() ?? result;
        connected = reaper.IsConnected;
        connection.ForeColor = connected ? Green : Muted;
        connection.Text = connected ? reaper.ReadSelectedTrack() ?? "● REAPER conectado" : "○ Nenhuma DAW conectada";
        if (connected && ++ticks >= 5)
        {
            ticks = 0;
            if (ReadCatalog())
                Redraw();
        }
        footer.ForeColor = connected && result == "inserted" ? Green : connected ? Amber : Muted;
        footer.Text = !connected ? "○  Abra o REAPER e execute a ponte NX-PLEX para inserir efeitos."
            : reaper.IsPending ? "●  Inserindo efeito no REAPER…"
            : result switch
            {
                "inserted" => $"●  FX · {requestedTitle} aberto na pista",
                "no_track" => "○  FX · Selecione uma pista no REAPER",
                "multiple_tracks" => "○  FX · Selecione apenas uma pista",
                "not_found" => "○  FX · Plug-in indisponível no REAPER",
                "timeout" => "○  FX · O REAPER não confirmou a inserção",
                "access_denied" => "○  FX · Sem acesso à pasta da conexão",
                "insert_failed" => "○  FX · O REAPER não conseguiu inserir o efeito",
                _ => "●  REAPER conectado"
            };
    }

    private bool ReadCatalog()
    {
        var entries = reaper.ReadCatalog();
        if (entries.Length == 0 || plugins.Select(plugin => plugin.Name).SequenceEqual(entries))
            return false;
        plugins = entries.Select(CatalogPlugin.Parse).ToArray();
        return true;
    }

    private void ShowConnection()
    {
        var bridge = Path.Combine(AppContext.BaseDirectory, "NX-PLEX-Bridge.lua");
        var answer = MessageBox.Show(this,
            "No REAPER, abra Actions → Show action list → New action → Load ReaScript. Escolha NX-PLEX-Bridge.lua e execute a ação.\n\nAbrir a localização do script?",
            "Conectar REAPER", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (answer == DialogResult.Yes)
            RunLocal(() =>
            {
                if (!File.Exists(bridge))
                    throw new FileNotFoundException("Extraia o ZIP inteiro para obter o script da ponte.");
                Process.Start("explorer.exe", $"/select,\"{bridge}\"");
            });
    }

    private void RunLocal(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException
            or System.Runtime.InteropServices.ExternalException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void Clear(Control parent)
    {
        while (parent.Controls.Count > 0)
            parent.Controls[0].Dispose();
    }

    private static GraphicsPath Rounded(Rectangle bounds, int diameter)
    {
        var shape = new GraphicsPath();
        shape.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        shape.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        shape.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        shape.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        shape.CloseFigure();
        return shape;
    }

    private static Rectangle Fit(Size size, Rectangle bounds)
    {
        var scale = Math.Min((double)bounds.Width / size.Width, (double)bounds.Height / size.Height);
        var w = Math.Max(1, (int)(size.Width * scale));
        var h = Math.Max(1, (int)(size.Height * scale));
        return new Rectangle(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
    }

    private sealed class PluginCard : Button
    {
        private readonly Image? artwork;
        private readonly Color tileColor;
        private readonly string initials;

        public PluginCard(CatalogPlugin plugin, Image? artwork, Color tileColor)
        {
            this.artwork = artwork;
            this.tileColor = tileColor;
            var words = plugin.Title.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            initials = string.Concat(words.Take(2).Select(word => word[0])).ToUpperInvariant();
            if (initials.Length == 0)
                initials = "FX";
            Font = new Font("Segoe UI", 22F, FontStyle.Bold);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Canvas);
            using var shape = Rounded(bounds, 14);

            var hovered = ClientRectangle.Contains(PointToClient(MousePosition));
            using var brush = new LinearGradientBrush(bounds,
                hovered ? ControlPaint.Light(tileColor, 0.25F) : tileColor,
                ControlPaint.Dark(tileColor, 0.15F), LinearGradientMode.Vertical);
            e.Graphics.FillPath(brush, shape);
            if (artwork is not null)
            {
                var saved = e.Graphics.Save();
                e.Graphics.SetClip(shape);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(artwork, Fit(artwork.Size, bounds));
                e.Graphics.Restore(saved);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, initials, Font, bounds, Ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            using var outline = new Pen(Focused ? Ink : ControlPaint.Light(tileColor, 0.18F));
            e.Graphics.DrawPath(outline, shape);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                artwork?.Dispose();
                Font.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class LogoSurface : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TranslateTransform(ClientSize.Width / 2F, ClientSize.Height / 2F);
            using var mark = new GraphicsPath();
            mark.AddBezier(-23, 9, -6, 6, 1, -7, 8, -26);
            mark.AddBezier(8, -26, 5, -6, 1, 0, 25, -12);
            mark.AddBezier(25, -12, 4, -1, -4, 8, -8, 26);
            mark.AddBezier(-8, 26, -7, 9, -6, 4, -23, 9);
            mark.CloseFigure();
            using var soft = new Pen(Color.FromArgb(48, 91, 169, 229), 6);
            using var fill = new SolidBrush(Color.FromArgb(227, 247, 255));
            e.Graphics.DrawPath(soft, mark);
            e.Graphics.FillPath(fill, mark);
        }
    }
}
