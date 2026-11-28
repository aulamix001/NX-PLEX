using System.Diagnostics;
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
    private const string BundleName = "NX-PLEX.vst3";
    private static readonly Color Background = Color.FromArgb(26, 25, 23);
    private static readonly Color Sidebar = Color.FromArgb(38, 36, 32);
    private static readonly Color Raised = Color.FromArgb(50, 46, 39);
    private static readonly Color Selected = Color.FromArgb(77, 62, 43);
    private static readonly Color Accent = Color.FromArgb(249, 197, 126);
    private static readonly Color Muted = Color.FromArgb(192, 185, 173);
    private static readonly Color Success = Color.FromArgb(166, 220, 173);
    private static readonly Color Border = Color.FromArgb(111, 102, 88);
    private readonly Panel main = new() { Dock = DockStyle.Fill };

    private readonly string bundle = Path.Combine(AppContext.BaseDirectory, BundleName);
    private readonly string vstFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", "Common", "VST3");

    private readonly FlowLayoutPanel content = new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoScroll = true,
        Padding = new Padding(24)
    };

    private readonly ReaperConnection reaper = new();
    private readonly System.Windows.Forms.Timer reaperTimer = new() { Interval = 400 };
    private Label? effectStatus;
    private Button? insertButton;
    private string? lastResult;
    private string? requestedPlugin;
    private Panel? catalogPage;
    private Label? catalogCount;
    private TextBox? catalogSearch;
    private ComboBox? formatFilter;
    private ComboBox? categoryFilter;
    private Label? targetTrack;
    private ListView? catalogList;
    private CatalogSection catalogSection;
    private readonly CatalogFavorites favorites = new();
    private string[] catalogNames = [];
    private readonly ImageList artwork = new()
    {
        ImageSize = new Size(144, 80),
        ColorDepth = ColorDepth.Depth32Bit
    };
    private int catalogTicks;
    private Rectangle dragBounds;

    public LauncherWindow()
    {
        Text = "NX-PLEX";
        ClientSize = new Size(1020, 660);
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Background;
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 11F);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 166));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var navigation = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(10, 20, 10, 10),
            BackColor = Sidebar, Margin = Padding.Empty
        };
        var brand = new Label { Text = "NX-PLEX", AutoSize = true, ForeColor = Accent,
            Font = new Font(Font, FontStyle.Bold), Margin = new Padding(6, 0, 0, 24) };
        var routes = new (string Text, Action Open)[]
        {
            ("Biblioteca REA", () => ShowCatalog(CatalogSection.All)),
            ("Efeitos", () => ShowCatalog(CatalogSection.Effects)),
            ("Instrumentos", () => ShowCatalog(CatalogSection.Instruments)),
            ("MIDI FX", () => ShowCatalog(CatalogSection.Midi)),
            ("Favoritos", () => ShowCatalog(CatalogSection.Favorites)),
            ("NX-PLEX VST3", ShowPlugin),
            ("Instalação", ShowInstallation)
        };
        var tabs = new List<Button>();
        void Navigate(Button active, Action openPage)
        {
            foreach (var entry in tabs)
            {
                entry.BackColor = entry == active ? Selected : Sidebar;
                entry.ForeColor = entry == active ? Accent : ForeColor;
            }
            openPage();
        }
        navigation.Controls.Add(brand);
        foreach (var (caption, openPage) in routes)
        {
            var tab = MakeButton(caption);
            tab.AutoSize = false;
            tab.Size = new Size(140, 36);
            tab.MinimumSize = Size.Empty;
            tab.TextAlign = ContentAlignment.MiddleLeft;
            tab.Margin = new Padding(0, 0, 0, 4);
            tab.FlatAppearance.BorderSize = 0;
            tab.Click += (_, _) => Navigate(tab, openPage);
            tabs.Add(tab);
            navigation.Controls.Add(tab);
        }
        layout.Controls.Add(navigation, 0, 0);
        main.Controls.Add(content);
        layout.Controls.Add(main, 1, 0);
        Controls.Add(layout);
        Navigate(tabs[0], routes[0].Open);
        reaperTimer.Tick += (_, _) => RefreshReaperState();
        reaperTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            reaperTimer.Dispose();
        base.Dispose(disposing);
        if (disposing)
            artwork.Dispose();
    }

    private bool BundleAvailable => File.Exists(Path.Combine(bundle, "Contents", "x86_64-win", BundleName));

    private void ShowPlugin()
    {
        ResetContent("NX-PLEX VST3");
        AddText("Efeito de ganho para áudio mono e estéreo.");
        if (!BundleAvailable)
        {
            AddText("Extraia o ZIP inteiro e mantenha a pasta NX-PLEX.vst3 ao lado deste aplicativo.");
            return;
        }

        AddText("Selecione uma pista no REAPER e clique no efeito abaixo.");
        insertButton = AddAction("NX-PLEX — Adicionar FX", () => InsertEffect());
        effectStatus = AddText("");
        effectStatus.AccessibleName = "Estado do efeito no REAPER";
        RefreshReaperState();

        var drag = MakeButton("Arrastar NX-PLEX.vst3");
        drag.Cursor = Cursors.Hand;
        drag.AccessibleDescription = "Arraste o pacote para uma pasta do Explorador ou para um destino que aceite arquivos VST3.";
        drag.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            var threshold = SystemInformation.DragSize;
            dragBounds = new Rectangle(e.X - threshold.Width / 2,
                e.Y - threshold.Height / 2, threshold.Width, threshold.Height);
        };
        drag.MouseMove += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || dragBounds.IsEmpty || dragBounds.Contains(e.Location))
                return;
            dragBounds = Rectangle.Empty;
            drag.DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { bundle }), DragDropEffects.Copy);
        };
        drag.MouseUp += (_, _) => dragBounds = Rectangle.Empty;
        content.Controls.Add(drag);

        AddText("Se a DAW aceitar um pacote VST3 externo, solte-o nela. Para usar o navegador de efeitos da DAW, instale pela aba Instalação e atualize a lista de plug-ins.");
        AddAction("Mostrar pacote", () => Process.Start("explorer.exe", $"/select,\"{bundle}\""));
    }

    private void InsertEffect(string? plugin = null)
    {
        if (reaper.IsPending || !reaper.IsConnected)
            return;
        try { reaper.RequestInsert(plugin); }
        catch (IOException) { lastResult = "access_denied"; RefreshReaperState(); return; }
        catch (UnauthorizedAccessException) { lastResult = "access_denied"; RefreshReaperState(); return; }
        lastResult = null;
        requestedPlugin = plugin is null ? "NX-PLEX" : CatalogPlugin.Parse(plugin).Title;
        RefreshReaperState();
    }

    private void ShowCatalog(CatalogSection section)
    {
        ResetContent();
        content.Visible = false;
        catalogSection = section;
        var heading = section switch
        {
            CatalogSection.Effects => "Efeitos",
            CatalogSection.Instruments => "Instrumentos",
            CatalogSection.Midi => "MIDI FX",
            CatalogSection.Favorites => "Favoritos",
            _ => "Biblioteca REA"
        };

        var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24), BackColor = Background };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = Padding.Empty };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var title = new Label { Text = heading, AutoSize = true, Font = new Font(Font.FontFamily, 25F, FontStyle.Bold) };
        var track = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(3, 4, 0, 16) };
        targetTrack = track;

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, AutoSize = true, Margin = Padding.Empty
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        var search = new TextBox
        {
            PlaceholderText = "Buscar plug-in por nome",
            AccessibleName = "Buscar plug-ins",
            Dock = DockStyle.Fill,
            BackColor = Raised,
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 12, 3)
        };
        ComboBox MakeFilter(string label, string[] choices)
        {
            var filter = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = label,
                BackColor = Raised,
                ForeColor = ForeColor,
                Margin = new Padding(0, 0, 8, 0)
            };
            filter.Items.AddRange(choices);
            filter.SelectedIndex = 0;
            filter.SelectedIndexChanged += (_, _) => FilterCatalog();
            return filter;
        }
        var formats = MakeFilter("Formato do plug-in", ["Todos os formatos", "JSFX", "VST / VST3", "CLAP", "Outros"]);
        var categories = MakeFilter("Categoria do efeito", CatalogPlugin.Categories);
        toolbar.Controls.Add(search, 0, 0);
        toolbar.Controls.Add(formats, 1, 0);
        toolbar.Controls.Add(categories, 2, 0);

        var columns = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(3, 10, 0, 8) };
        catalogCount = columns;
        var list = new ListView
        {
            View = View.LargeIcon,
            Dock = DockStyle.Fill,
            LargeImageList = artwork,
            MultiSelect = false,
            ShowItemToolTips = true,
            LabelWrap = true,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = Padding.Empty,
            BackColor = Sidebar,
            ForeColor = ForeColor,
            AccessibleName = "Plug-ins do REAPER"
        };
        effectStatus = new Label
        {
            AutoEllipsis = true, Dock = DockStyle.Fill, Height = 28, Margin = new Padding(0, 10, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft, AccessibleName = "Estado do efeito no REAPER"
        };

        var menu = new ContextMenuStrip();
        var setImage = menu.Items.Add("Associar captura…");
        var favorite = menu.Items.Add("Adicionar aos favoritos");
        menu.Opening += (_, e) =>
        {
            e.Cancel = list.SelectedItems.Count != 1;
            if (!e.Cancel && list.SelectedItems[0].Tag is CatalogPlugin plugin)
                favorite.Text = favorites.Contains(plugin.Name) ? "Remover dos favoritos" : "Adicionar aos favoritos";
        };
        setImage.Click += (_, _) =>
        {
            if (list.SelectedItems.Count == 1)
                AssignArtwork(list.SelectedItems[0]);
        };
        favorite.Click += (_, _) =>
        {
            if (list.SelectedItems.Count != 1 || list.SelectedItems[0].Tag is not CatalogPlugin plugin)
                return;
            try
            {
                favorites.Toggle(plugin.Name);
                FilterCatalog();
            }
            catch (IOException error) { MessageBox.Show(this, error.Message, Text); }
            catch (UnauthorizedAccessException error) { MessageBox.Show(this, error.Message, Text); }
        };
        list.ContextMenuStrip = menu;
        list.Disposed += (_, _) => menu.Dispose();

        catalogList = list;
        catalogSearch = search;
        formatFilter = formats;
        categoryFilter = categories;
        search.TextChanged += (_, _) => FilterCatalog();
        list.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && list.GetItemAt(e.X, e.Y)?.Tag is CatalogPlugin plugin)
                InsertEffect(plugin.Name);
        };
        list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && list.SelectedItems.Count == 1
                && list.SelectedItems[0].Tag is CatalogPlugin plugin)
            {
                e.SuppressKeyPress = true;
                InsertEffect(plugin.Name);
            }
        };

        grid.Controls.Add(title, 0, 0);
        grid.Controls.Add(track, 0, 1);
        grid.Controls.Add(toolbar, 0, 2);
        grid.Controls.Add(columns, 0, 3);
        grid.Controls.Add(list, 0, 4);
        grid.Controls.Add(effectStatus, 0, 5);
        page.Controls.Add(grid);
        catalogPage = page;
        main.Controls.Add(page);
        page.BringToFront();

        catalogNames = reaper.ReadCatalog();
        FilterCatalog();
        RefreshReaperState();
    }

    private void FilterCatalog()
    {
        if (catalogList is not { } list || catalogSearch is not { } search)
            return;

        var query = search.Text.Trim();
        var selectedFormat = formatFilter?.SelectedIndex switch
        {
            1 => PluginFormat.Jsfx,
            2 => PluginFormat.Vst,
            3 => PluginFormat.Clap,
            4 => PluginFormat.Other,
            _ => (PluginFormat?)null
        };
        var selectedCategory = categoryFilter is { SelectedIndex: > 0, SelectedItem: string category }
            ? category : null;
        var entries = catalogNames.Select(CatalogPlugin.Parse)
            .Where(plugin => catalogSection switch
            {
                CatalogSection.All => true,
                CatalogSection.Favorites => favorites.Contains(plugin.Name),
                _ => plugin.Section == catalogSection
            })
            .Where(plugin => !selectedFormat.HasValue || plugin.Format == selectedFormat.Value)
            .Where(plugin => selectedCategory is null || plugin.Category == selectedCategory)
            .Where(plugin => plugin.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(plugin => plugin.Title, StringComparer.CurrentCultureIgnoreCase);
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (var plugin in entries)
            {
                var image = ArtworkIndex(plugin.Name);
                var item = new ListViewItem(plugin.Title, image < 0 ? FormatArtwork(plugin.Format) : image)
                {
                    Tag = plugin,
                    ToolTipText = plugin.Name + " · " + plugin.Category
                        + (favorites.Contains(plugin.Name) ? " · Favorito" : "")
                };
                list.Items.Add(item);
            }
            if (catalogCount is not null)
            {
                catalogCount.Text = list.Items.Count switch
                {
                    0 when catalogNames.Length == 0 => "Abra a ponte no REAPER para carregar a biblioteca.",
                    0 when catalogSection == CatalogSection.Favorites && query.Length == 0 =>
                        "Use o menu de um plug-in para adicionar aos favoritos.",
                    0 => "Nenhum resultado para os filtros atuais.",
                    1 => "1 plug-in",
                    _ => $"{list.Items.Count} plug-ins"
                };
            }
        }
        finally
        {
            list.EndUpdate();
        }
    }

    private int FormatArtwork(PluginFormat format)
    {
        var key = "format/" + format;
        var index = artwork.Images.IndexOfKey(key);
        if (index >= 0)
            return index;

        using var image = new Bitmap(artwork.ImageSize.Width, artwork.ImageSize.Height);
        using var graphics = Graphics.FromImage(image);
        var label = format switch
        {
            PluginFormat.Jsfx => "JSFX",
            PluginFormat.Vst => "VST",
            PluginFormat.Clap => "CLAP",
            _ => "FX"
        };
        graphics.Clear(Raised);
        using var line = new Pen(Border);
        graphics.DrawRectangle(line, 0, 0, image.Width - 1, image.Height - 1);
        using var font = new Font(Font.FontFamily, 15F, FontStyle.Bold);
        TextRenderer.DrawText(graphics, label, font, new Rectangle(Point.Empty, image.Size),
            Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        artwork.Images.Add(key, image);
        return artwork.Images.Count - 1;
    }

    private static string ArtworkPath(string name)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(name)));
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NX-PLEX", "Imagens", key + ".png");
    }

    private int ArtworkIndex(string name)
    {
        _ = artwork.Handle;
        var index = artwork.Images.IndexOfKey(name);
        if (index >= 0 || !File.Exists(ArtworkPath(name)))
            return index;

        try
        {
            using var picture = Image.FromFile(ArtworkPath(name));
            artwork.Images.Add(name, picture);
            return artwork.Images.Count - 1;
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException
            or System.Runtime.InteropServices.ExternalException)
        {
            return -1;
        }
    }

    private void AssignArtwork(ListViewItem item)
    {
        if (item.Tag is not CatalogPlugin plugin)
            return;
        using var dialog = new OpenFileDialog
        {
            Title = "Escolher imagem do plug-in",
            Filter = "Imagens (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            using var thumbnail = new Bitmap(artwork.ImageSize.Width, artwork.ImageSize.Height);
            using (var source = Image.FromFile(dialog.FileName))
            using (var graphics = Graphics.FromImage(thumbnail))
            {
                graphics.Clear(Sidebar);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                var scale = Math.Min((double)thumbnail.Width / source.Width,
                    (double)thumbnail.Height / source.Height);
                var width = (int)Math.Max(1, source.Width * scale);
                var height = (int)Math.Max(1, source.Height * scale);
                graphics.DrawImage(source, (thumbnail.Width - width) / 2,
                    (thumbnail.Height - height) / 2, width, height);
            }

            var path = ArtworkPath(plugin.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            thumbnail.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            _ = artwork.Handle;
            var index = artwork.Images.IndexOfKey(plugin.Name);
            if (index >= 0)
                artwork.Images[index] = thumbnail;
            else
            {
                artwork.Images.Add(plugin.Name, thumbnail);
                index = artwork.Images.Count - 1;
            }
            item.ImageIndex = index;
            item.ListView?.Invalidate();
        }
        catch (Exception error) when (error is IOException or ArgumentException or UnauthorizedAccessException
            or System.Runtime.InteropServices.ExternalException)
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowInstallation()
    {
        ResetContent("Instalação");
        AddText("Instale o pacote na pasta VST3 do seu usuário e atualize a lista de plug-ins na DAW.");
        AddText(vstFolder);
        AddText("Para conectar o REAPER, carregue NX-PLEX-Bridge.lua em Actions → Show action list → New action → Load ReaScript. Selecione a ação e clique Run.");
        AddAction("Mostrar script do REAPER", () =>
        {
            var script = Path.Combine(AppContext.BaseDirectory, "NX-PLEX-Bridge.lua");
            Process.Start("explorer.exe", $"/select,\"{script}\"");
        });
        var status = AddText(Directory.Exists(Path.Combine(vstFolder, BundleName))
            ? "Já existe uma cópia instalada nesta pasta."
            : "O NX-PLEX ainda não está instalado nesta pasta.");
        var install = AddAction("Instalar para este usuário", () => status.Text = InstallBundle());
        install.Enabled = BundleAvailable;
        AddAction("Abrir pasta VST3", () =>
        {
            Directory.CreateDirectory(vstFolder);
            Process.Start(new ProcessStartInfo(vstFolder) { UseShellExecute = true });
        });
    }

    private string InstallBundle()
    {
        var destination = Path.Combine(vstFolder, BundleName);
        if (Directory.Exists(destination))
            return "Já existe uma cópia instalada nesta pasta.";
        Directory.CreateDirectory(vstFolder);
        var staging = Path.Combine(vstFolder, $".nxplex-{Guid.NewGuid():N}");
        try
        {
            foreach (var source in Directory.EnumerateFiles(bundle, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(staging, Path.GetRelativePath(bundle, source));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
            }
            Directory.Move(staging, destination);
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
        return "Instalado. Atualize a lista de plug-ins na DAW.";
    }

    private void RefreshReaperState()
    {
        lastResult = reaper.ReadResult() ?? lastResult;

        if (effectStatus is null)
            return;

        var connected = reaper.IsConnected;
        if (targetTrack is not null)
            targetTrack.Text = connected ? reaper.ReadSelectedTrack() ?? "Selecione uma pista no REAPER para inserir o efeito."
                : "REAPER desconectado · ative a ponte em Instalação";
        if (insertButton is not null)
            insertButton.Enabled = connected && !reaper.IsPending;
        if (catalogList is not null)
        {
            catalogList.Enabled = connected;
            if (connected && ++catalogTicks >= 5)
            {
                catalogTicks = 0;
                var names = reaper.ReadCatalog();
                if (!catalogNames.SequenceEqual(names))
                {
                    catalogNames = names;
                    FilterCatalog();
                }
            }
        }
        effectStatus.ForeColor = connected && lastResult is "inserted"
            ? Success : connected ? Accent : Muted;
        effectStatus.Text = !connected ? "○ FX · REAPER desconectado"
            : reaper.IsPending ? "● FX · Inserindo…"
            : lastResult switch
            {
                "inserted" => $"● FX · Inserido na pista: {requestedPlugin}",
                "no_track" => "○ FX · Selecione uma pista no REAPER",
                "multiple_tracks" => "○ FX · Selecione apenas uma pista",
                "not_found" => "○ FX · Plug-in indisponível. Atualize a lista de efeitos no REAPER.",
                "timeout" => "○ FX · O REAPER não confirmou a inserção",
                "access_denied" => "○ FX · Sem acesso à pasta da conexão",
                "insert_failed" => "○ FX · O REAPER não conseguiu inserir o efeito",
                _ => "● FX · REAPER conectado"
            };
    }

    private void ResetContent(string? title = null)
    {
        catalogPage?.Dispose();
        catalogPage = null;
        content.Visible = true;
        catalogCount = null;
        formatFilter = null;
        categoryFilter = null;
        targetTrack = null;
        insertButton = null;
        effectStatus = null;
        catalogList = null;
        catalogSearch = null;
        catalogTicks = 0;
        while (content.Controls.Count > 0)
            content.Controls[0].Dispose();
        if (title is null)
            return;
        var heading = AddText(title);
        heading.Font = new Font(Font.FontFamily, 25F, FontStyle.Bold);
        heading.ForeColor = ForeColor;
    }

    private Label AddText(string text)
    {
        var label = new Label { Text = text, AutoSize = true, MaximumSize = new Size(460, 0),
            ForeColor = Muted, Margin = new Padding(0, 0, 0, 14) };
        content.Controls.Add(label);
        return label;
    }

    private Button AddAction(string caption, Action action)
    {
        var button = MakeButton(caption);
        button.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception error) { MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        content.Controls.Add(button);
        return button;
    }

    private static Button MakeButton(string caption)
    {
        var button = new Button
        {
            Text = caption, AutoSize = true, MinimumSize = new Size(0, 42),
            FlatStyle = FlatStyle.Flat, BackColor = Sidebar, ForeColor = Color.WhiteSmoke,
            Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 0, 0, 12)
        };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Raised;
        button.FlatAppearance.MouseDownBackColor = Selected;
        return button;
    }
}
