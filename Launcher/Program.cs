using System.Diagnostics;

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
        var installTab = MakeButton("Instalação");
        pluginTab.Width = installTab.Width = 140;

        void Navigate(bool plugin)
        {
            pluginTab.BackColor = plugin ? Color.FromArgb(53, 70, 89) : Sidebar;
            installTab.BackColor = plugin ? Sidebar : Color.FromArgb(53, 70, 89);
            if (plugin)
                ShowPlugin();
            else
                ShowInstallation();
        }

        pluginTab.Click += (_, _) => Navigate(true);
        installTab.Click += (_, _) => Navigate(false);
        navigation.Controls.AddRange([brand, pluginTab, installTab]);
        layout.Controls.Add(navigation, 0, 0);
        layout.Controls.Add(content, 1, 0);
        Controls.Add(layout);
        Navigate(true);
        reaperTimer.Tick += (_, _) => RefreshReaperState();
        reaperTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            reaperTimer.Dispose();
        base.Dispose(disposing);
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
        insertButton = AddAction("NX-PLEX — Adicionar FX", () =>
        {
            lastResult = null;
            reaper.RequestInsert();
            RefreshReaperState();
        });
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

        if (insertButton is null || effectStatus is null)
            return;

        var connected = reaper.IsConnected;
        insertButton.Enabled = connected && !reaper.IsPending;
        effectStatus.ForeColor = connected && lastResult is "inserted"
            ? Color.LightGreen : connected ? Accent : Muted;
        effectStatus.Text = !connected ? "○ FX · REAPER desconectado"
            : reaper.IsPending ? "● FX · Inserindo…"
            : lastResult switch
            {
                "inserted" => "● FX · NX-PLEX inserido na pista",
                "no_track" => "○ FX · Selecione uma pista no REAPER",
                "multiple_tracks" => "○ FX · Selecione apenas uma pista",
                "not_found" => "○ FX · Instale o NX-PLEX e atualize os VSTs no REAPER",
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
