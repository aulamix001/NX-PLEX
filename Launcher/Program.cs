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
    private static readonly Color Background = Color.FromArgb(20, 24, 32);
    private static readonly Color Sidebar = Color.FromArgb(30, 36, 48);
    private static readonly Color Accent = Color.FromArgb(160, 215, 255);
    private static readonly Color Muted = Color.FromArgb(175, 187, 204);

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
    private TextBox? catalogSearch;
    private ListView? catalogList;
    private string[] catalogNames = [];
    private readonly ImageList artwork = new()
    {
        ImageSize = new Size(112, 64),
        ColorDepth = ColorDepth.Depth32Bit
    };
    private int catalogTicks;
    private Rectangle dragBounds;

    public LauncherWindow()
    {
        Text = "NX-PLEX";
        ClientSize = new Size(760, 440);
        MinimumSize = new Size(700, 460);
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
            WrapContents = false, Padding = new Padding(10, 20, 10, 10),
            BackColor = Sidebar, Margin = Padding.Empty
        };
        var brand = new Label { Text = "NX-PLEX", AutoSize = true, ForeColor = Accent,
            Font = new Font(Font, FontStyle.Bold), Margin = new Padding(6, 0, 0, 24) };
        var pluginTab = MakeButton("Plug-in");
        var reaTab = MakeButton("REA");
        var installTab = MakeButton("Instalação");
        pluginTab.Width = reaTab.Width = installTab.Width = 140;

        void Navigate(Button active, Action page)
        {
            foreach (var tab in new[] { pluginTab, reaTab, installTab })
                tab.BackColor = tab == active ? Color.FromArgb(53, 70, 89) : Sidebar;
            page();
        }

        pluginTab.Click += (_, _) => Navigate(pluginTab, ShowPlugin);
        reaTab.Click += (_, _) => Navigate(reaTab, ShowCatalog);
        installTab.Click += (_, _) => Navigate(installTab, ShowInstallation);
        navigation.Controls.AddRange([brand, pluginTab, reaTab, installTab]);
        layout.Controls.Add(navigation, 0, 0);
        layout.Controls.Add(content, 1, 0);
        Controls.Add(layout);
        Navigate(pluginTab, ShowPlugin);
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
        lastResult = null;
        reaper.RequestInsert(plugin);
        requestedPlugin = plugin ?? "NX-PLEX";
        RefreshReaperState();
    }

    private void ShowCatalog()
    {
        ResetContent("REA · Biblioteca do REAPER");
        AddText("Selecione uma pista no REAPER e clique no plug-in para inserir e abrir o efeito.");
        effectStatus = AddText("");
        effectStatus.AccessibleName = "Estado do efeito no REAPER";

        var search = new TextBox { PlaceholderText = "Buscar por nome ou formato", Width = 450 };
        var list = new ListView
        {
            View = View.Tile,
            TileSize = new Size(425, 72),
            LargeImageList = artwork,
            MultiSelect = false,
            Size = new Size(450, 205),
            BackColor = Sidebar,
            ForeColor = Color.WhiteSmoke,
            AccessibleName = "Plug-ins do REAPER"
        };
        list.Columns.Add("Plug-in");
        var menu = new ContextMenuStrip();
        var setImage = menu.Items.Add("Associar imagem…");
        menu.Opening += (_, e) => e.Cancel = list.SelectedItems.Count != 1;
        setImage.Click += (_, _) => AssignArtwork(list.SelectedItems[0]);
        list.ContextMenuStrip = menu;
        list.Disposed += (_, _) => menu.Dispose();
        catalogList = list;
        catalogSearch = search;
        search.TextChanged += (_, _) => FilterCatalog();
        list.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && list.GetItemAt(e.X, e.Y) is { } item)
                InsertEffect(item.Text);
        };
        list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && list.SelectedItems.Count == 1)
            {
                e.SuppressKeyPress = true;
                InsertEffect(list.SelectedItems[0].Text);
            }
        };
        content.Controls.Add(search);
        content.Controls.Add(list);
        AddText("Para associar uma captura de tela, clique com o botão direito no plug-in.");
        catalogNames = reaper.ReadCatalog();
        FilterCatalog();
        RefreshReaperState();
    }

    private void FilterCatalog()
    {
        if (catalogList is not { } list || catalogSearch is not { } search)
            return;

        var query = search.Text.Trim();
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (var name in catalogNames)
                if (name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                    list.Items.Add(name, ArtworkIndex(name));
        }
        finally
        {
            list.EndUpdate();
        }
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

            var path = ArtworkPath(item.Text);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            thumbnail.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            _ = artwork.Handle;
            var index = artwork.Images.IndexOfKey(item.Text);
            if (index >= 0)
                artwork.Images[index] = thumbnail;
            else
            {
                artwork.Images.Add(item.Text, thumbnail);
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
        if (insertButton is not null)
            insertButton.Enabled = connected && !reaper.IsPending;
        if (catalogList is not null)
        {
            catalogList.Enabled = connected && !reaper.IsPending;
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
            ? Color.LightGreen : connected ? Accent : Muted;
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

    private void ResetContent(string title)
    {
        insertButton = null;
        effectStatus = null;
        catalogList = null;
        catalogSearch = null;
        catalogTicks = 0;
        while (content.Controls.Count > 0)
            content.Controls[0].Dispose();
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
        button.FlatAppearance.BorderColor = Color.FromArgb(81, 95, 114);
        return button;
    }
}
