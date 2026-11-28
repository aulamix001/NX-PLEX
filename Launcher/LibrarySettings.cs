using System.Drawing.Drawing2D;
using System.Text.Json;

namespace NxPlex;

internal sealed class LibraryPreferences
{
    private static readonly string PathOnDisk = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NX-PLEX", "ajustes.json");

    public bool HideAfterLoading { get; set; }
    public bool TitleBar { get; set; }
    public bool DetectNewPlugins { get; set; } = true;
    public string Theme { get; set; } = "Metal";
    public int Zoom { get; set; } = 100;
    public int TileSize { get; set; } = 130;
    public int Uniformity { get; set; }
    public bool DoubleWidth { get; set; } = true;

    [System.Text.Json.Serialization.JsonIgnore]
    public int CardWidth => Math.Clamp(TileSize * Zoom / 100, 94, 246);

    [System.Text.Json.Serialization.JsonIgnore]
    public Color Tone => Theme switch
    {
        "Tinta" => Color.FromArgb(22, 22, 24),
        "Grafite" => Color.FromArgb(36, 49, 56),
        "Quente" => Color.FromArgb(62, 47, 34),
        "Branco" => Color.FromArgb(104, 105, 107),
        "Claro" => Color.FromArgb(70, 90, 101),
        "Rosa" => Color.FromArgb(101, 52, 79),
        _ => Color.FromArgb(54, 54, 60)
    };

    public static LibraryPreferences Load()
    {
        try
        {
            var result = JsonSerializer.Deserialize<LibraryPreferences>(File.ReadAllText(PathOnDisk));
            if (result is null)
                return new();
            result.Zoom = Math.Clamp(result.Zoom, 80, 200);
            result.TileSize = Math.Clamp(result.TileSize, 110, 180);
            result.Uniformity = Math.Clamp(result.Uniformity, 0, 100);
            return result;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOnDisk)!);
        var temporary = PathOnDisk + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this));
            File.Move(temporary, PathOnDisk, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

internal sealed partial class LauncherWindow
{
    private readonly LibraryPreferences Preferences = LibraryPreferences.Load();
    private bool keepOpenForRequest;

    private sealed class LibraryMenuRenderer : ToolStripProfessionalRenderer
    {
        public LibraryMenuRenderer() : base(new LibraryColors()) { RoundedEdges = true; }

        private sealed class LibraryColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Chrome;
            public override Color MenuBorder => Rule;
            public override Color MenuItemBorder => Rule;
            public override Color MenuItemSelected => Raised;
            public override Color MenuItemSelectedGradientBegin => Raised;
            public override Color MenuItemSelectedGradientEnd => Raised;
            public override Color SeparatorDark => Rule;
            public override Color SeparatorLight => Rule;
        }
    }

    private void ShowSettings(string initialPage = "Geral")
    {
        using var window = new Form
        {
            Text = "Ajustes", ClientSize = new Size(770, 760), MinimumSize = new Size(690, 540),
            StartPosition = FormStartPosition.CenterParent, Font = Font, ForeColor = Ink, BackColor = Canvas,
            ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false
        };
        using var preview = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
        DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
        var shell = Grid(1, 3);
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 51));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
        var heading = new Label();
        ConfigureStatus(heading, Chrome, Ink);
        heading.Text = "Ajustes";
        heading.Font = new Font(Font, FontStyle.Bold);
        shell.Controls.Add(heading, 0, 0);
        var body = Grid(2, 1);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 196));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var navigation = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(9, 12, 7, 8), BackColor = Chrome, Margin = Padding.Empty
        };
        var page = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            Padding = new Padding(22, 17, 17, 12), BackColor = Canvas, Margin = Padding.Empty
        };
        var routes = new Dictionary<string, Button>(StringComparer.Ordinal);
        void ResizeRows()
        {
            foreach (Control row in page.Controls)
                if (row is Panel)
                    row.Width = Math.Max(370, page.ClientSize.Width - page.Padding.Horizontal - 18);
        }
        page.Resize += (_, _) => ResizeRows();

        void Section(string label)
        {
            page.Controls.Add(new Label { Text = label.ToUpperInvariant(), AutoSize = true, ForeColor = Muted,
                Margin = new Padding(2, 13, 0, 7) });
        }
        void Row(string label, Control input)
        {
            var frame = new Panel { Height = 51, BackColor = Field, Margin = new Padding(0, 0, 0, 2) };
            var text = new Label
            {
                Dock = DockStyle.Fill, Text = label, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Ink, AutoEllipsis = true, Padding = new Padding(14, 0, 8, 0)
            };
            var slot = new Panel { Dock = DockStyle.Right, Width = input.Width + 25, Padding = new Padding(8, 9, 13, 9) };
            input.Dock = DockStyle.Fill;
            slot.Controls.Add(input);
            frame.Controls.Add(text);
            frame.Controls.Add(slot);
            page.Controls.Add(frame);
        }
        void Toggle(string label, bool selected, Action<bool> set)
        {
            var toggle = new SettingsSwitch { Checked = selected, Width = 47, AccessibleName = label };
            toggle.CheckedChanged += (_, _) => set(toggle.Checked);
            Row(label, toggle);
        }
        void ActionRow(string label, string action, Action run) => Row(label, Command(action, run, 150));
        void Note(string label)
        {
            page.Controls.Add(new Label { Text = label, ForeColor = Muted, AutoSize = true,
                MaximumSize = new Size(460, 0), Margin = new Padding(4, 9, 0, 10) });
        }

        void DrawPage(string selected)
        {
            Clear(page);
            foreach (var (label, button) in routes)
                button.BackColor = label == selected ? Raised : Chrome;
            switch (selected)
            {
                case "Geral":
                    Section("Janela");
                    Toggle("Fechar depois de carregar", Preferences.HideAfterLoading, value => Preferences.HideAfterLoading = value);
                    Note("Shift+clique abre o efeito e mantém o NX-PLEX aberto.");
                    Toggle("Barra de título", Preferences.TitleBar, value => Preferences.TitleBar = value);
                    Section("Atualizações");
                    Toggle("Detectar novos plug-ins no REAPER", Preferences.DetectNewPlugins,
                        value => Preferences.DetectNewPlugins = value);
                    ActionRow("Configuração e conexão", "Conectar REAPER", ShowConnection);
                    break;
                case "Aparência":
                    var view = new Panel { BackColor = Field, Height = 300, Margin = new Padding(0) };
                    view.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = preview });
                    page.Controls.Add(view);
                    Section("Tema");
                    var themes = new Panel { Height = 48, BackColor = Field };
                    var colors = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
                    var options = new Dictionary<string, Button>();
                    foreach (var name in new[] { "Tinta", "Metal", "Grafite", "Quente", "Branco", "Claro", "Rosa" })
                    {
                        var option = Command(name, () =>
                        {
                            Preferences.Theme = name;
                            foreach (var (key, value) in options)
                                value.BackColor = key == name ? Rule : Field;
                        }, 60);
                        option.Height = 34;
                        option.Margin = new Padding(2, 4, 2, 2);
                        option.BackColor = Preferences.Theme == name ? Rule : Field;
                        options.Add(name, option);
                        colors.Controls.Add(option);
                    }
                    themes.Controls.Add(colors);
                    page.Controls.Add(themes);
                    Section("Zoom");
                    Row("Escala dos cartões", SelectValue(["80%", "90%", "100%", "110%", "125%", "150%", "175%", "200%"],
                        Preferences.Zoom + "%", value => Preferences.Zoom = int.Parse(value.TrimEnd('%'))));
                    Section("Plugins");
                    Row("Tamanho", Slider(110, 180, Preferences.TileSize, value => Preferences.TileSize = value));
                    Row("Uniformidade", Slider(0, 100, Preferences.Uniformity, value => Preferences.Uniformity = value));
                    Section("Decks");
                    Row("Largura quando fixado", SelectValue(["Simples", "Dupla"], Preferences.DoubleWidth ? "Dupla" : "Simples",
                        value => Preferences.DoubleWidth = value == "Dupla"));
                    break;
                case "Biblioteca":
                    Section("Plugins");
                    ActionRow($"{plugins.Length} encontrados", "Atualizar lista", () => { ReadCatalog(); Redraw(); DrawPage(selected); });
                    ActionRow("Saúde da biblioteca", "Ver resumo", ShowLibraryHealth);
                    ActionRow("Pasta de miniaturas", "Abrir no Explorer", () =>
                    {
                        var path = Path.GetDirectoryName(ArtworkPath("NX-PLEX"))!;
                        RunLocal(() => { Directory.CreateDirectory(path); System.Diagnostics.Process.Start(
                            new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); });
                    });
                    break;
                case "Atalhos":
                    Section("Biblioteca");
                    Note("Ctrl+F  Buscar\nCtrl+Alt+D  Ocultar a janela\nEnter  Carregar o item selecionado\nShift+clique  Carregar e manter a janela aberta");
                    break;
                case "Remoto":
                    Section("Conexão");
                    Note("A ponte se comunica com o REAPER neste computador.");
                    ActionRow(connected ? "REAPER conectado" : "Nenhuma DAW conectada", "Configurar ponte", ShowConnection);
                    break;
                case "Licença":
                    Section("NX-PLEX");
                    Note("Aplicativo local de organização de plug-ins para o REAPER.");
                    break;
                default:
                    Section("Ajuda");
                    Note("Selecione uma pista no REAPER e clique no efeito que deseja abrir.");
                    ActionRow("Ponte do REAPER", "Ver instruções", ShowConnection);
                    break;
            }
            ResizeRows();
        }

        foreach (var name in new[] { "Geral", "Atalhos", "Aparência", "Biblioteca", "Remoto", "Licença", "Ajuda" })
        {
            var route = Command(name, () => DrawPage(name), 174);
            route.TextAlign = ContentAlignment.MiddleLeft;
            route.Padding = new Padding(9, 0, 0, 0);
            navigation.Controls.Add(route);
            routes.Add(name, route);
        }
        body.Controls.Add(navigation, 0, 0);
        body.Controls.Add(page, 1, 0);
        shell.Controls.Add(body, 0, 1);
        var version = new Label { Text = "NX-PLEX" };
        ConfigureStatus(version, Chrome, Muted);
        shell.Controls.Add(version, 0, 2);
        window.Controls.Add(shell);
        DrawPage(initialPage);
        window.ShowDialog(this);
        RunLocal(Preferences.Save);
        ApplyPreferences();
    }

    private void ApplyPreferences()
    {
        FormBorderStyle = Preferences.TitleBar ? FormBorderStyle.Sizable : FormBorderStyle.None;
        UpdateWindowContour();
        gallery.BackColor = Preferences.Theme == "Metal" ? Canvas : ControlPaint.Dark(Preferences.Tone, .35F);
        Redraw();
    }

    private void ShowLibraryHealth()
    {
        var withArtwork = plugins.Count(plugin => File.Exists(ArtworkPath(plugin.Name)));
        MessageBox.Show(this, $"{plugins.Length} itens disponíveis.\n{withArtwork} com imagem associada.\n{plugins.Length - withArtwork} sem imagem.",
            "Saúde da biblioteca", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static ComboBox SelectValue(string[] choices, string selected, Action<string> set)
    {
        var select = new ComboBox { Width = 177, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Raised, ForeColor = Ink };
        select.Items.AddRange(choices);
        select.SelectedIndex = Math.Max(0, Array.IndexOf(choices, selected));
        select.SelectedIndexChanged += (_, _) => { if (select.SelectedItem is string value) set(value); };
        return select;
    }

    private static TrackBar Slider(int min, int max, int value, Action<int> set)
    {
        var slider = new TrackBar { Width = 178, Minimum = min, Maximum = max, TickStyle = TickStyle.None, Value = Math.Clamp(value, min, max) };
        slider.ValueChanged += (_, _) => set(slider.Value);
        return slider;
    }

    private sealed class SettingsSwitch : CheckBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Field);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, (ClientSize.Height - 24) / 2, ClientSize.Width - 1, 24);
            using var track = Rounded(bounds, 24);
            using var fill = new SolidBrush(Checked ? Color.FromArgb(207, 207, 202) : Color.FromArgb(17, 17, 18));
            using var outline = new Pen(Focused ? Ink : Rule);
            e.Graphics.FillPath(fill, track);
            e.Graphics.DrawPath(outline, track);
            var thumb = new Rectangle(Checked ? bounds.Right - 21 : 3, bounds.Top + 3, 18, 18);
            using var dot = new LinearGradientBrush(thumb, Color.WhiteSmoke, Color.FromArgb(182, 184, 179), LinearGradientMode.Vertical);
            e.Graphics.FillEllipse(dot, thumb);
        }
    }
}
