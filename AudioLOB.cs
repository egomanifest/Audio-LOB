using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using NAudio.Wave;
using NAudio.Vorbis;

namespace DoKSoundSwap
{
    internal sealed class IconLogoView : Control
    {
        private readonly Icon logoIcon;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int width, int height, uint step, IntPtr flickerFreeBrush, uint flags);

        public IconLogoView(Icon icon)
        {
            logoIcon = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (logoIcon == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            int iconWidth = Math.Max(1, logoIcon.Width);
            int iconHeight = Math.Max(1, logoIcon.Height);
            double scale = Math.Min((ClientSize.Width - 8.0) / iconWidth, (ClientSize.Height - 8.0) / iconHeight);
            int drawWidth = Math.Max(1, (int)Math.Round(iconWidth * scale));
            int drawHeight = Math.Max(1, (int)Math.Round(iconHeight * scale));
            int drawX = (ClientSize.Width - drawWidth) / 2;
            int drawY = (ClientSize.Height - drawHeight) / 2;
            IntPtr hdc = e.Graphics.GetHdc();
            try { DrawIconEx(hdc, drawX, drawY, logoIcon.Handle, drawWidth, drawHeight, 0, IntPtr.Zero, 3); }
            finally { e.Graphics.ReleaseHdc(hdc); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && logoIcon != null) logoIcon.Dispose();
            base.Dispose(disposing);
        }
    }

    internal static class DarkScrollBarTheme
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr handle, string applicationName, string idList);

        public static void Apply(Control control)
        {
            EventHandler apply = delegate
            {
                try { if (control.IsHandleCreated) SetWindowTheme(control.Handle, "DarkMode_Explorer", control is ScrollBar ? "ScrollBar" : null); }
                catch { }
            };
            control.HandleCreated += apply;
            if (control.IsHandleCreated) apply(control, EventArgs.Empty);
        }
    }

    internal sealed class AudioLobColorTable : ProfessionalColorTable
    {
        private static readonly Color Panel = Color.FromArgb(35, 35, 35);
        private static readonly Color Surface = Color.FromArgb(55, 55, 55);
        private static readonly Color Bar = Color.FromArgb(105, 106, 106);
        private static readonly Color Hover = Color.FromArgb(130, 45, 50);
        public override Color ToolStripDropDownBackground { get { return Panel; } }
        public override Color MenuBorder { get { return Color.Black; } }
        public override Color MenuItemBorder { get { return Color.Black; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Surface; } }
        public override Color MenuItemPressedGradientMiddle { get { return Surface; } }
        public override Color MenuItemPressedGradientEnd { get { return Surface; } }
        public override Color ImageMarginGradientBegin { get { return Panel; } }
        public override Color ImageMarginGradientMiddle { get { return Panel; } }
        public override Color ImageMarginGradientEnd { get { return Panel; } }
        public override Color MenuStripGradientBegin { get { return Bar; } }
        public override Color MenuStripGradientEnd { get { return Bar; } }
        public override Color ToolStripGradientBegin { get { return Bar; } }
        public override Color ToolStripGradientMiddle { get { return Bar; } }
        public override Color ToolStripGradientEnd { get { return Bar; } }
        public override Color ToolStripBorder { get { return Color.Black; } }
        public override Color SeparatorDark { get { return Color.Black; } }
        public override Color SeparatorLight { get { return Bar; } }
    }

    internal sealed class AudioLobToolStripRenderer : ToolStripProfessionalRenderer
    {
        public AudioLobToolStripRenderer() : base(new AudioLobColorTable()) { RoundedEdges = false; }
    }

    internal sealed class DarkDataGridView : DataGridView
    {
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkScrollBarTheme.Apply(VerticalScrollBar);
            DarkScrollBarTheme.Apply(HorizontalScrollBar);
        }
    }

    internal sealed class VoiceClip
    {
        public string Pack { get; set; }
        public string ClipName { get; set; }
        public string TargetReference { get; set; }
        public string AssetPath { get; set; }
        public string SearchText { get { return Pack + " " + ClipName + " " + TargetReference + " " + AssetPath; } }
    }

    internal sealed class AudioAsset
    {
        public string SourceFile { get; set; }
        public long PathId { get; set; }
        public string ClipName { get; set; }
        public string Details { get; set; }
        public string ManifestAssetPath { get; set; }
        public int Channels { get; set; }
        public int SampleRate { get; set; }
        public int BitsPerSample { get; set; }
        public string CompressionFormat { get; set; }
        public string SearchText { get { return SourceFile + " " + ClipName + " " + Details; } }
    }

    internal sealed class ReplacementHistoryEntry
    {
        public string Installed { get; set; }
        public string ClipName { get; set; }
        public string Pack { get; set; }
        public string TargetReference { get; set; }
        public string SourceWavPath { get; set; }
        public string ReplacementFile { get { return Path.GetFileName(SourceWavPath ?? ""); } }
    }

    internal sealed class AudioExtractorPanel : UserControl
    {
        private sealed class ExtractionJob
        {
            public string SourceFile;
            public long PathId;
            public bool WholeAsset;
        }

        private string gameFolder;
        private readonly List<AudioAsset> allAssets;
        private readonly TextBox search = new TextBox();
        private readonly TextBox output = new TextBox();
        private readonly DataGridView grid = new DarkDataGridView();
        private readonly Label state = new Label();
        private readonly Button selectedButton = new Button();
        private readonly Button selectVisibleButton = new Button();
        private readonly Button clearSelectionButton = new Button();
        private readonly Button selectedAssetsButton = new Button();
        private Process activeProcess;
        private readonly Queue<ExtractionJob> extractionQueue = new Queue<ExtractionJob>();
        private int extractionJobCount;
        private int completedJobs;
        private int extractedClips;
        private int extractionIssues;

        public AudioExtractorPanel(string initialGameFolder, List<AudioAsset> catalog)
        {
            gameFolder = initialGameFolder;
            allAssets = catalog;
            BackColor = Color.FromArgb(35, 35, 35);
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Consolas", 9F);
            Build();
            search.TextChanged += delegate { RefreshRows(); };
            output.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DoK Audio Extracts");
            state.Text = allAssets.Count + " audio clips indexed. Select one clip or extract every AudioClip from the selected asset file.";
        }

        public void RefreshRows()
        {
            string q = search.Text.Trim(); IEnumerable<AudioAsset> rows = allAssets;
            if (q.Length > 0) rows = rows.Where(a => a.SearchText.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            grid.DataSource = new BindingList<AudioAsset>(rows.Take(1500).ToList());
            state.Text = "Showing up to 1,500 of " + allAssets.Count + " clips.";
        }

        public void SetGameFolder(string path) { gameFolder = path; }
        public void SetSearch(string query) { if (search.Text != query) search.Text = query; else RefreshRows(); }

        private void Build()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.Padding = new Padding(10); root.ColumnCount = 1; root.RowCount = 5;
            root.BackColor = Color.FromArgb(35, 35, 35); root.ForeColor = Color.WhiteSmoke;
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false; grid.MultiSelect = true; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false;
            grid.Columns.Add(Column("Clip", "ClipName", 210)); grid.Columns.Add(Column("Asset file", "SourceFile", 365)); grid.Columns.Add(Column("Path ID", "PathId", 75)); grid.Columns.Add(Column("Format", "Details", 160));
            grid.BackgroundColor = Color.FromArgb(35, 35, 35); grid.GridColor = Color.Black; grid.BorderStyle = BorderStyle.FixedSingle; grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(105, 106, 106); grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.DefaultCellStyle.BackColor = Color.FromArgb(55, 55, 55); grid.DefaultCellStyle.ForeColor = Color.White; grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(172, 50, 50); grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Font = new Font("Consolas", 8.5F);
            root.Controls.Add(grid, 0, 0);
            root.Controls.Add(MakeRow("Save extracts to", output, "Browse..."), 0, 1);
            FlowLayoutPanel actions = new FlowLayoutPanel(); actions.Dock = DockStyle.Fill; actions.WrapContents = false;
            selectedButton.Text = "Extract selected clips"; selectedButton.Width = 142; selectedButton.BackColor = Color.FromArgb(217, 87, 99); selectedButton.ForeColor = Color.Black; selectedButton.Click += delegate { StartBatchExtract(false); };
            selectVisibleButton.Text = "Select visible"; selectVisibleButton.Width = 88; selectVisibleButton.Click += delegate { foreach (DataGridViewRow row in grid.Rows) row.Selected = true; };
            clearSelectionButton.Text = "Clear"; clearSelectionButton.Width = 58; clearSelectionButton.Click += delegate { grid.ClearSelection(); };
            actions.Controls.Add(selectedButton); actions.Controls.Add(selectVisibleButton); actions.Controls.Add(clearSelectionButton); root.Controls.Add(actions, 0, 2);
            FlowLayoutPanel assetActions = new FlowLayoutPanel(); assetActions.Dock = DockStyle.Fill; assetActions.WrapContents = false;
            selectedAssetsButton.Text = "Extract all from selected assets"; selectedAssetsButton.Width = 245; selectedAssetsButton.Click += delegate { StartBatchExtract(true); };
            assetActions.Controls.Add(selectedAssetsButton); root.Controls.Add(assetActions, 0, 3);
            state.Dock = DockStyle.Fill; state.Padding = new Padding(4); root.Controls.Add(state, 0, 4);
            Controls.Add(root);
            Style(root);
        }

        private static void Style(Control c)
        {
            if (c is DataGridView) return;
            c.BackColor = Color.FromArgb(35, 35, 35);
            c.ForeColor = Color.WhiteSmoke;
            if (c is TextBox) { c.BackColor = Color.FromArgb(55, 55, 55); c.ForeColor = Color.White; c.Font = new Font("Consolas", 9F); }
            if (c is Button) { c.BackColor = Color.FromArgb(105, 106, 106); c.ForeColor = Color.White; ((Button)c).FlatStyle = FlatStyle.Flat; ((Button)c).FlatAppearance.BorderColor = Color.Black; ((Button)c).FlatAppearance.BorderSize = 2; c.Font = new Font("Consolas", 8F, FontStyle.Bold); }
            foreach (Control child in c.Controls) Style(child);
        }

        private static DataGridViewTextBoxColumn Column(string title, string property, int width)
        {
            return new DataGridViewTextBoxColumn { HeaderText = title, DataPropertyName = property, Width = width, SortMode = DataGridViewColumnSortMode.Automatic };
        }

        private Control MakeRow(string label, TextBox box, string buttonText)
        {
            TableLayoutPanel row = new TableLayoutPanel(); row.Dock = DockStyle.Fill; row.ColumnCount = 3;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, buttonText == null ? 1 : 110));
            Label caption = new Label { Text = label, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
            box.Dock = DockStyle.Fill; box.Margin = new Padding(3, 6, 3, 3); row.Controls.Add(caption, 0, 0); row.Controls.Add(box, 1, 0);
            if (buttonText != null) { Button b = new Button { Text = buttonText, Dock = DockStyle.Fill }; b.Click += delegate { using (FolderBrowserDialog d = new FolderBrowserDialog()) { if (Directory.Exists(box.Text)) d.SelectedPath = box.Text; if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.SelectedPath; } }; row.Controls.Add(b, 2, 0); }
            return row;
        }

        private void StartBatchExtract(bool wholeAsset)
        {
            List<AudioAsset> selected = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.DataBoundItem as AudioAsset).Where(a => a != null).ToList();
            if (selected.Count == 0) { MessageBox.Show(this, "Select one or more clips first.", Text); return; }
            if (!Directory.Exists(gameFolder)) { MessageBox.Show(this, "Choose a valid game folder in the main window first.", Text); return; }
            if (String.IsNullOrWhiteSpace(output.Text)) { MessageBox.Show(this, "Choose an output folder.", Text); return; }
            try { Directory.CreateDirectory(output.Text); }
            catch (Exception ex) { MessageBox.Show(this, "Could not create output folder: " + ex.Message, Text); return; }
            if (activeProcess != null && !activeProcess.HasExited) return;
            if (extractionQueue.Count > 0) return;
            IEnumerable<ExtractionJob> jobs = wholeAsset
                ? selected.GroupBy(a => a.SourceFile, StringComparer.OrdinalIgnoreCase).Select(g => new ExtractionJob { SourceFile = g.Key, WholeAsset = true })
                : selected.Select(a => new ExtractionJob { SourceFile = a.SourceFile, PathId = a.PathId });
            foreach (ExtractionJob job in jobs) extractionQueue.Enqueue(job);
            extractionJobCount = extractionQueue.Count; completedJobs = 0; extractedClips = 0; extractionIssues = 0;
            SetExtractionControls(false); StartNextExtractionJob();
        }

        private void StartNextExtractionJob()
        {
            if (extractionQueue.Count == 0)
            {
                SetExtractionControls(true);
                state.Text = "Extraction finished: " + extractedClips + " clip(s), " + extractionIssues + " issue(s).";
                return;
            }
            ExtractionJob job = extractionQueue.Dequeue();
            string helper; string assetFolder;
            try { helper = EnsureHelper(); assetFolder = MakeAssetOutputFolder(job.SourceFile); Directory.CreateDirectory(assetFolder); }
            catch (Exception ex) { completedJobs++; extractionIssues++; state.Text = "Extraction could not prepare: " + ex.Message; StartNextExtractionJob(); return; }
            ProcessStartInfo psi = new ProcessStartInfo(); psi.FileName = helper; psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.Arguments = (job.WholeAsset ? "bundle" : "one") + " --game-root " + Quote(gameFolder) + " --source-file " + Quote(job.SourceFile) + " --output-dir " + Quote(assetFolder);
            if (!job.WholeAsset) psi.Arguments += " --path-id " + job.PathId.ToString();
            psi.WorkingDirectory = Path.GetDirectoryName(helper);
            state.Text = "Extracting " + (completedJobs + 1) + " / " + extractionJobCount + ": " + Path.GetFileName(job.SourceFile);
            Process process = new Process(); process.StartInfo = psi; process.EnableRaisingEvents = true; activeProcess = process;
            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) BeginInvoke((MethodInvoker)delegate { UpdateProgress(e.Data); }); };
            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) BeginInvoke((MethodInvoker)delegate { state.Text = e.Data; }); };
            process.Exited += delegate { BeginInvoke((MethodInvoker)delegate {
                int exitCode = process.ExitCode; completedJobs++;
                if (exitCode != 0) extractionIssues++;
                process.Dispose(); if (activeProcess == process) activeProcess = null;
                StartNextExtractionJob();
            }); };
            try { process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine(); }
            catch (Exception ex) { process.Dispose(); activeProcess = null; completedJobs++; extractionIssues++; state.Text = "Extraction could not start: " + ex.Message; StartNextExtractionJob(); }
        }

        private string MakeAssetOutputFolder(string sourceFile)
        {
            string folder = (sourceFile ?? "asset").Replace('/', '_').Replace('\\', '_');
            foreach (char invalid in Path.GetInvalidFileNameChars()) folder = folder.Replace(invalid, '_');
            return Path.Combine(output.Text, folder);
        }

        private void SetExtractionControls(bool enabled)
        {
            selectedButton.Enabled = enabled; selectVisibleButton.Enabled = enabled; clearSelectionButton.Enabled = enabled; selectedAssetsButton.Enabled = enabled;
        }

        private void UpdateProgress(string line)
        {
            if (line.StartsWith("PROGRESS:"))
            {
                string[] values = line.Substring(9).Split(':');
                state.Text = values.Length >= 4 ? "Extracting assets " + values[0] + " / " + values[1] + ". " + values[2] + " clip(s), " + values[3] + " issue(s)." : "Extracting asset clips: " + line.Substring(9).Replace(":", " / ");
            }
            else if (line.StartsWith("DONE:"))
            {
                string[] counts = line.Substring(5).Split(':'); int clipCount, issueCount;
                if (counts.Length > 0 && Int32.TryParse(counts[0], out clipCount)) extractedClips += clipCount;
                if (counts.Length > 1 && Int32.TryParse(counts[1], out issueCount)) extractionIssues += issueCount;
            }
            else if (line.StartsWith("FATAL:")) state.Text = "Extraction failed: " + line.Substring(6);
            else if (line.StartsWith("ERROR:")) state.Text = "Skipped an unreadable clip. Continuing...";
        }

        private static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }

        private static string EnsureHelper()
        {
            string folder = Path.Combine(Path.GetTempPath(), "AudioLOB"); Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "DoKAudioExtract.exe");
            byte[] bytes; using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DoKSoundSwap.DoKAudioExtract.exe"))
            { if (s == null) throw new FileNotFoundException("Embedded audio extraction tool is missing."); using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); bytes = m.ToArray(); } }
            if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length) File.WriteAllBytes(path, bytes);
            return path;
        }
    }

    internal sealed class MainForm : Form
    {
        private const string ProductId = "org.dok.soundswap";
        private const string ProductFolder = "DoKSoundSwap";
        private readonly List<VoiceClip> allClips = new List<VoiceClip>();
        private readonly List<AudioAsset> allAudioAssets = new List<AudioAsset>();
        private readonly TextBox gamePath = new TextBox();
        private readonly TextBox searchBox = new TextBox();
        private readonly Button favoriteButton = new Button();
        private readonly Button favoritesFilterButton = new Button();
        private readonly TextBox replacementPath = new TextBox();
        private readonly DataGridView clipGrid = new DarkDataGridView();
        private readonly Label status = new Label();
        private readonly Button installButton = new Button();
        private readonly Button uninstallButton = new Button();
        private readonly Button playClipButton = new Button();
        private readonly Button stopClipButton = new Button();
        private readonly Color background = Color.FromArgb(35, 35, 35);
        private readonly Color surface = Color.FromArgb(55, 55, 55);
        private readonly Color foreground = Color.WhiteSmoke;
        private readonly Color accent = Color.FromArgb(217, 87, 99);
        private readonly HashSet<string> favoriteClipKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ReplacementHistoryEntry> replacementHistory = new List<ReplacementHistoryEntry>();
        private bool favoritesOnly;
        private bool fullScreen;
        private Rectangle windowedBounds;
        private FormBorderStyle windowedBorderStyle;
        private FormWindowState windowedState;
        private TableLayoutPanel rootLayout;
        private MenuStrip menuStrip;
        private Label footerLabel;
        private ToolStripMenuItem fullScreenMenuItem;
        private AudioExtractorPanel extractorPanel;
        private Process catalogProcess;
        private Process previewExtractProcess;
        private readonly object previewPathLock = new object();
        private string previewExtractedPath;
        private string previewTempFolder;
        private string previewClipName;
        private WaveStream previewReader;
        private WaveOutEvent previewOutput;
        private EventHandler<StoppedEventArgs> previewStoppedHandler;
        private string catalogDirectory;
        private bool catalogLoaded;

        public MainForm()
        {
            Text = "AudioLOB";
            ClientSize = new System.Drawing.Size(1072, 760);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            KeyPreview = true;
            KeyDown += HandleFullScreenKeys;
            FormClosing += delegate { StopVoicePreview(null); };
            BackColor = background;
            ForeColor = foreground;
            Font = new Font("Consolas", 9F);
            SetWindowIcon();
            LoadFavorites();
            LoadReplacementHistory();
            StartPosition = FormStartPosition.CenterScreen;
            gamePath.Text = @"C:\Program Files (x86)\Steam\steamapps\common\Deserts of Kharak";
            catalogDirectory = GetCatalogDirectory(gamePath.Text);
            BuildLayout();
            Shown += delegate { LoadLocalCatalogs(); if (!catalogLoaded) StartCatalogGeneration(); };
            status.Text = "Search for a voice clip, choose a PCM WAV replacement, then install the reversible mod.";
        }

        private void BuildLayout()
        {
            rootLayout = new TableLayoutPanel();
            rootLayout.Dock = DockStyle.Fill; rootLayout.ColumnCount = 1; rootLayout.RowCount = 3; rootLayout.Padding = new Padding(10);
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); rootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            Controls.Add(rootLayout);

            menuStrip = new MenuStrip();
            menuStrip.BackColor = Color.FromArgb(105, 106, 106);
            menuStrip.ForeColor = Color.White;
            menuStrip.RenderMode = ToolStripRenderMode.Professional;
            AudioLobToolStripRenderer menuRenderer = new AudioLobToolStripRenderer();
            menuStrip.Renderer = menuRenderer;
            ToolStripMenuItem viewMenu = new ToolStripMenuItem("View");
            viewMenu.BackColor = background; viewMenu.ForeColor = foreground;
            fullScreenMenuItem = new ToolStripMenuItem("Full screen (F11)");
            fullScreenMenuItem.ToolTipText = "Press F11 to toggle full screen; press Esc to exit it.";
            fullScreenMenuItem.Click += delegate { ToggleFullScreen(); };
            viewMenu.DropDownItems.Add(fullScreenMenuItem);
            viewMenu.DropDown.Renderer = menuRenderer; viewMenu.DropDown.BackColor = background; viewMenu.DropDown.ForeColor = foreground; viewMenu.DropDown.Padding = new Padding(2);
            foreach (ToolStripItem item in viewMenu.DropDownItems) { item.BackColor = surface; item.ForeColor = foreground; item.Font = new Font("Consolas", 9F); }
            ToolStripMenuItem toolsMenu = new ToolStripMenuItem("Tools");
            toolsMenu.BackColor = background; toolsMenu.ForeColor = foreground;
            ToolStripMenuItem rebuildItem = new ToolStripMenuItem("Regenerate local sound lists");
            rebuildItem.Click += delegate { StartCatalogGeneration(); };
            toolsMenu.DropDownItems.Add(rebuildItem);
            ToolStripMenuItem historyItem = new ToolStripMenuItem("Replacement history...");
            historyItem.Click += delegate { ShowReplacementHistory(); };
            toolsMenu.DropDownItems.Add(historyItem);
            toolsMenu.DropDown.Renderer = menuRenderer;
            toolsMenu.DropDown.BackColor = background; toolsMenu.DropDown.ForeColor = foreground; toolsMenu.DropDown.Padding = new Padding(2);
            foreach (ToolStripItem item in toolsMenu.DropDownItems) { item.BackColor = surface; item.ForeColor = foreground; item.Font = new Font("Consolas", 9F); }
            menuStrip.Items.Add(viewMenu); menuStrip.Items.Add(toolsMenu);
            MainMenuStrip = menuStrip;
            menuStrip.Dock = DockStyle.Fill;
            rootLayout.Controls.Add(menuStrip, 0, 0);
            TableLayoutPanel content = new TableLayoutPanel(); content.Dock = DockStyle.Fill; content.ColumnCount = 2; content.RowCount = 1; content.Padding = new Padding(0, 5, 0, 5);
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35)); content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));

            TableLayoutPanel leftStack = new TableLayoutPanel(); leftStack.Dock = DockStyle.Fill; leftStack.ColumnCount = 1; leftStack.RowCount = 2; leftStack.Padding = new Padding(0, 0, 6, 0);
            leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 78)); leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
            TableLayoutPanel extractorBox = new TableLayoutPanel(); extractorBox.Dock = DockStyle.Fill; extractorBox.ColumnCount = 1; extractorBox.RowCount = 2; extractorBox.Padding = new Padding(5); extractorBox.BackColor = background;
            extractorBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); extractorBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Label extractorTitle = new Label { Text = "EXTRACTOR", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Color.FromArgb(105, 106, 106), Font = new Font("Consolas", 10F, FontStyle.Bold) };
            extractorBox.Controls.Add(extractorTitle, 0, 0);
            extractorPanel = new AudioExtractorPanel(gamePath.Text, allAudioAssets); extractorPanel.Dock = DockStyle.Fill;
            extractorBox.Controls.Add(extractorPanel, 0, 1);
            leftStack.Controls.Add(extractorBox, 0, 0);

            TableLayoutPanel brandBox = new TableLayoutPanel(); brandBox.Dock = DockStyle.Fill; brandBox.ColumnCount = 2; brandBox.RowCount = 1; brandBox.Padding = new Padding(6); brandBox.Margin = new Padding(5, 4, 5, 4); brandBox.BackColor = background; brandBox.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            brandBox.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76)); brandBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            IconLogoView logo = new IconLogoView(CreateEmbeddedLogoIcon()); logo.Dock = DockStyle.Fill; logo.Margin = new Padding(3); logo.BackColor = background; logo.AccessibleName = "AudioLOB logo";
            TextBox brandText = new TextBox(); brandText.Dock = DockStyle.Fill; brandText.Multiline = true; brandText.ReadOnly = true; brandText.BorderStyle = BorderStyle.FixedSingle; brandText.BackColor = surface; brandText.ForeColor = foreground; brandText.Font = new Font("Consolas", 9F, FontStyle.Bold); brandText.Text = "AudioLOB - A Custom Windows Utility Application designed to ease sound modification inside Deserts of kharak.\r\nA fan project by EgoManifest"; brandText.Margin = new Padding(6, 3, 3, 3);
            brandBox.Controls.Add(logo, 0, 0); brandBox.Controls.Add(brandText, 1, 0);
            leftStack.Controls.Add(brandBox, 0, 1);

            TableLayoutPanel mainBox = new TableLayoutPanel(); mainBox.Dock = DockStyle.Fill; mainBox.ColumnCount = 1; mainBox.RowCount = 2; mainBox.Padding = new Padding(6); mainBox.BackColor = background; mainBox.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            mainBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); mainBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Label mainTitle = new Label { Text = "audio-library-of-babel-toolkit", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Color.FromArgb(105, 106, 106), Font = new Font("Consolas", 12F, FontStyle.Bold) };
            mainBox.Controls.Add(mainTitle, 0, 0);
            TableLayoutPanel mainContent = new TableLayoutPanel(); mainContent.Dock = DockStyle.Fill; mainContent.ColumnCount = 1; mainContent.RowCount = 6;
            mainContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); mainContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); mainContent.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); mainContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); mainContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); mainContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            mainContent.Controls.Add(MakePathRow("Game folder", gamePath, "Browse...", BrowseGame), 0, 0);
            searchBox.Font = new Font("Consolas", 11F, FontStyle.Regular);
            mainContent.Controls.Add(MakeSearchRow(), 0, 1);
            searchBox.TextChanged += delegate { RefreshClipList(); if (extractorPanel != null) extractorPanel.SetSearch(GetPlainSearchTerms(searchBox.Text)); };

            clipGrid.Dock = DockStyle.Fill;
            clipGrid.BackgroundColor = surface;
            clipGrid.GridColor = Color.Black;
            clipGrid.BorderStyle = BorderStyle.FixedSingle;
            clipGrid.ForeColor = foreground;
            clipGrid.EnableHeadersVisualStyles = false;
            clipGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(105, 106, 106);
            clipGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            clipGrid.DefaultCellStyle.BackColor = surface;
            clipGrid.DefaultCellStyle.ForeColor = foreground;
            clipGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(172, 50, 50);
            clipGrid.DefaultCellStyle.SelectionForeColor = Color.White;
            clipGrid.ReadOnly = true;
            clipGrid.AllowUserToAddRows = false;
            clipGrid.AllowUserToDeleteRows = false;
            clipGrid.AllowUserToResizeRows = false;
            clipGrid.MultiSelect = false;
            clipGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            clipGrid.AutoGenerateColumns = false;
            clipGrid.RowHeadersVisible = false;
            clipGrid.SelectionChanged += delegate { UpdateFavoriteButton(); UpdateClipPlaybackButtons(); };
            clipGrid.Columns.Add(MakeColumn("Voice pack", "Pack", 110));
            clipGrid.Columns.Add(MakeColumn("Clip name", "ClipName", 310));
            clipGrid.Columns.Add(MakeColumn("Game clip reference", "TargetReference", 380));
            clipGrid.Columns.Add(MakeColumn("Bundled asset", "AssetPath", 600));
            mainContent.Controls.Add(clipGrid, 0, 2);
            mainContent.Controls.Add(MakePathRow("Replacement WAV", replacementPath, "Choose WAV...", BrowseReplacement), 0, 3);

            FlowLayoutPanel playbackRow = new FlowLayoutPanel(); playbackRow.Dock = DockStyle.Fill; playbackRow.WrapContents = false;
            playClipButton.Text = "Play selected clip"; playClipButton.Width = 150; playClipButton.Height = 30; playClipButton.Click += PreviewSelectedVoiceClip;
            stopClipButton.Text = "Stop preview"; stopClipButton.Width = 116; stopClipButton.Height = 30; stopClipButton.Enabled = false; stopClipButton.Click += delegate { StopVoicePreview("Preview stopped."); };
            playbackRow.Controls.Add(playClipButton); playbackRow.Controls.Add(stopClipButton); mainContent.Controls.Add(playbackRow, 0, 4);
            ToolTip previewTip = new ToolTip(); previewTip.SetToolTip(playClipButton, "Play the selected game voice clip in AudioLOB."); previewTip.SetToolTip(stopClipButton, "Stop the current game audio preview.");

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Fill;
            bottom.FlowDirection = FlowDirection.LeftToRight;
            bottom.WrapContents = true;
            installButton.Text = "Install replacement";
            installButton.Width = 160;
            installButton.Height = 30;
            installButton.BackColor = accent;
            installButton.ForeColor = Color.Black;
            installButton.FlatStyle = FlatStyle.Flat;
            installButton.FlatAppearance.BorderColor = Color.Black;
            installButton.FlatAppearance.BorderSize = 2;
            installButton.Click += InstallReplacement;
            uninstallButton.Text = "Remove replacement";
            uninstallButton.Width = 160;
            uninstallButton.Height = 30;
            uninstallButton.Click += UninstallReplacement;
            status.AutoSize = false;
            status.Width = 320;
            status.Height = 56;
            status.Padding = new Padding(8, 4, 0, 0);
            bottom.Controls.Add(installButton);
            bottom.Controls.Add(uninstallButton);
            bottom.Controls.Add(status);
            mainContent.Controls.Add(bottom, 0, 5);
            mainBox.Controls.Add(mainContent, 0, 1);
            content.Controls.Add(leftStack, 0, 0); content.Controls.Add(mainBox, 1, 0);
            rootLayout.Controls.Add(content, 0, 1);

            footerLabel = new Label();
            footerLabel.Text = "Made by Egomanifest - https://github.com/egomanifest";
            footerLabel.Dock = DockStyle.Fill;
            footerLabel.Height = 18;
            footerLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            footerLabel.ForeColor = Color.FromArgb(217, 87, 99);
            footerLabel.Font = new System.Drawing.Font("Consolas", 8F);
            rootLayout.Controls.Add(footerLabel, 0, 2);
            ApplyTheme(this);
            footerLabel.ForeColor = Color.FromArgb(217, 87, 99);
            status.ForeColor = accent;
            UpdateFavoriteButton(); UpdateFavoritesFilterButton();
            extractorTitle.BackColor = Color.FromArgb(105, 106, 106); extractorTitle.ForeColor = Color.White;
            mainTitle.BackColor = Color.FromArgb(105, 106, 106); mainTitle.ForeColor = Color.White;
        }

        private void HandleFullScreenKeys(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11) { ToggleFullScreen(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape && fullScreen) { ToggleFullScreen(); e.Handled = true; e.SuppressKeyPress = true; }
        }

        private void ToggleFullScreen()
        {
            if (!fullScreen)
            {
                windowedBounds = Bounds; windowedState = WindowState; windowedBorderStyle = FormBorderStyle;
                fullScreen = true;
                menuStrip.Visible = false; footerLabel.Visible = false;
                rootLayout.RowStyles[0].Height = 0; rootLayout.RowStyles[2].Height = 0;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                fullScreen = false;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = windowedBorderStyle;
                Bounds = windowedBounds;
                WindowState = windowedState;
                rootLayout.RowStyles[0].Height = 26; rootLayout.RowStyles[2].Height = 20;
                menuStrip.Visible = true; footerLabel.Visible = true;
            }
            fullScreenMenuItem.Checked = fullScreen;
        }

        private void ApplyTheme(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is TextBox) { control.BackColor = surface; control.ForeColor = foreground; }
                else if (control is Button) {
                    if (control == installButton) { control.BackColor = accent; control.ForeColor = Color.FromArgb(17, 29, 23); }
                    else { control.BackColor = Color.FromArgb(105, 106, 106); control.ForeColor = Color.White; }
                    ((Button)control).FlatStyle = FlatStyle.Flat;
                    ((Button)control).FlatAppearance.BorderColor = Color.Black;
                    ((Button)control).FlatAppearance.BorderSize = 2;
                }
                else if (!(control is DataGridView) && !(control is MenuStrip)) { control.BackColor = background; control.ForeColor = foreground; }
                if (control.HasChildren) ApplyTheme(control);
            }
        }

        private void SetWindowIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DoKSoundSwap.AudioLOB.ico"))
            {
                if (stream != null) Icon = new Icon(stream);
            }
        }

        private static Icon CreateEmbeddedLogoIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DoKSoundSwap.AudioLOB.ico"))
            {
                if (stream == null) return null;
                return new Icon(stream);
            }
        }

        private static DataGridViewTextBoxColumn MakeColumn(string title, string property, int width)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.HeaderText = title;
            column.DataPropertyName = property;
            column.Width = width;
            column.SortMode = DataGridViewColumnSortMode.Automatic;
            return column;
        }

        private Control MakeSearchRow()
        {
            TableLayoutPanel row = new TableLayoutPanel(); row.Dock = DockStyle.Fill; row.ColumnCount = 4; row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            Label caption = new Label { Text = "Search sounds", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft };
            searchBox.Dock = DockStyle.Fill; searchBox.Margin = new Padding(3, 7, 5, 4);
            favoriteButton.Width = 36; favoriteButton.Dock = DockStyle.Fill; favoriteButton.Margin = new Padding(2, 5, 3, 3); favoriteButton.Font = new Font("Segoe UI Symbol", 12F, FontStyle.Bold); favoriteButton.Click += ToggleSelectedFavorite;
            favoritesFilterButton.Text = "All clips"; favoritesFilterButton.Dock = DockStyle.Fill; favoritesFilterButton.Margin = new Padding(3, 5, 3, 3); favoritesFilterButton.Font = new Font("Consolas", 8F, FontStyle.Bold); favoritesFilterButton.Click += delegate { favoritesOnly = !favoritesOnly; UpdateFavoritesFilterButton(); RefreshClipList(); };
            ToolTip tip = new ToolTip();
            tip.SetToolTip(searchBox, "Filters: faction:name, unit:name, action:name, asset:name. Example: faction:coalition action:attack");
            tip.SetToolTip(favoriteButton, "Add or remove the selected clip from favorites.");
            tip.SetToolTip(favoritesFilterButton, "Show all clips or only your favorited clips.");
            row.Controls.Add(caption, 0, 0); row.Controls.Add(searchBox, 1, 0); row.Controls.Add(favoriteButton, 2, 0); row.Controls.Add(favoritesFilterButton, 3, 0);
            return row;
        }

        private sealed class SearchFilter
        {
            public string Name;
            public string Value;
        }

        private static List<string> ParseSearch(string query, out List<SearchFilter> filters)
        {
            List<string> textTerms = new List<string>(); filters = new List<SearchFilter>();
            string[] tokens = (query ?? "").Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                int colon = token.IndexOf(':');
                if (colon > 0 && colon < token.Length - 1)
                {
                    string name = token.Substring(0, colon).ToLowerInvariant();
                    if (name == "fac") name = "faction";
                    if (name == "act") name = "action";
                    if (name == "ref") name = "asset";
                    if (name == "faction" || name == "unit" || name == "action" || name == "asset")
                    { filters.Add(new SearchFilter { Name = name, Value = token.Substring(colon + 1) }); continue; }
                }
                textTerms.Add(token);
            }
            return textTerms;
        }

        private static string GetPlainSearchTerms(string query)
        {
            List<SearchFilter> ignored; return String.Join(" ", ParseSearch(query, out ignored).ToArray());
        }

        private static string NormalizeFilter(string value)
        {
            StringBuilder normalized = new StringBuilder();
            foreach (char c in (value ?? "").ToLowerInvariant()) if (Char.IsLetterOrDigit(c)) normalized.Append(c);
            return normalized.ToString();
        }

        private static bool ContainsFilterValue(string text, string value)
        {
            string needle = NormalizeFilter(value); if (needle.Length == 0) return true;
            return NormalizeFilter(text).IndexOf(needle, StringComparison.Ordinal) >= 0;
        }

        private static string GetUnitName(VoiceClip clip)
        {
            string path = clip.AssetPath ?? ""; int english = path.IndexOf("/English/", StringComparison.OrdinalIgnoreCase);
            if (english >= 0)
            {
                string[] parts = path.Substring(english + 9).Split('/');
                if (parts.Length > 1) return parts[1];
            }
            string[] targetParts = (clip.TargetReference ?? "").Split('/');
            return targetParts.Length > 1 ? targetParts[1] : "";
        }

        private static bool MatchesFilter(VoiceClip clip, SearchFilter filter)
        {
            if (filter.Name == "faction")
            {
                string[] packParts = (clip.Pack ?? "").Split('/');
                return ContainsFilterValue(packParts.Length == 0 ? "" : packParts[packParts.Length - 1], filter.Value);
            }
            if (filter.Name == "unit") return ContainsFilterValue(GetUnitName(clip), filter.Value);
            if (filter.Name == "asset") return ContainsFilterValue(clip.AssetPath + " " + clip.TargetReference, filter.Value);
            string action = filter.Value.ToLowerInvariant();
            if (action == "attack") action = "atk";
            else if (action == "encounter" || action == "contact" || action == "enemy") action = "enc";
            else if (action == "move" || action == "movement") action = "mov";
            else if (action == "select" || action == "selection") action = "sel";
            else if (action == "ability") action = "abt";
            return ContainsFilterValue(clip.ClipName + " " + clip.TargetReference, action);
        }

        private static string FavoriteKey(VoiceClip clip)
        {
            return clip == null ? "" : (clip.Pack ?? "") + "\t" + (clip.TargetReference ?? "") + "\t" + (clip.ClipName ?? "");
        }

        private string GetFavoritesPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLOB", "favorites.txt");
        }

        private void LoadFavorites()
        {
            try
            {
                string path = GetFavoritesPath(); if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    try { favoriteClipKeys.Add(Encoding.UTF8.GetString(Convert.FromBase64String(line))); }
                    catch { }
                }
            }
            catch { }
        }

        private void SaveFavorites()
        {
            string path = GetFavoritesPath(); Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(path, favoriteClipKeys.Select(k => Convert.ToBase64String(Encoding.UTF8.GetBytes(k))).ToArray(), Encoding.UTF8);
        }

        private string GetReplacementHistoryPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLOB", "replacement-history.tsv");
        }

        private static string EncodeHistoryField(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
        }

        private static string DecodeHistoryField(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }

        private void LoadReplacementHistory()
        {
            try
            {
                string path = GetReplacementHistoryPath(); if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] fields = line.Split('\t'); if (fields.Length != 5) continue;
                    try { replacementHistory.Add(new ReplacementHistoryEntry { Installed = DecodeHistoryField(fields[0]), ClipName = DecodeHistoryField(fields[1]), Pack = DecodeHistoryField(fields[2]), TargetReference = DecodeHistoryField(fields[3]), SourceWavPath = DecodeHistoryField(fields[4]) }); }
                    catch { }
                }
            }
            catch { }
        }

        private void SaveReplacementHistory()
        {
            string path = GetReplacementHistoryPath(); Directory.CreateDirectory(Path.GetDirectoryName(path));
            string[] lines = replacementHistory.Take(100).Select(h => String.Join("\t", new string[] { EncodeHistoryField(h.Installed), EncodeHistoryField(h.ClipName), EncodeHistoryField(h.Pack), EncodeHistoryField(h.TargetReference), EncodeHistoryField(h.SourceWavPath) })).ToArray();
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }

        private void RecordReplacementHistory(VoiceClip clip, string wav)
        {
            replacementHistory.Insert(0, new ReplacementHistoryEntry { Installed = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), ClipName = clip.ClipName, Pack = clip.Pack, TargetReference = clip.TargetReference, SourceWavPath = Path.GetFullPath(wav) });
            if (replacementHistory.Count > 100) replacementHistory.RemoveRange(100, replacementHistory.Count - 100);
            SaveReplacementHistory();
        }

        private void ShowReplacementHistory()
        {
            using (Form dialog = new Form())
            {
                dialog.Text = "Replacement history"; dialog.ClientSize = new Size(690, 430); dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false; dialog.MinimizeBox = false; dialog.StartPosition = FormStartPosition.CenterParent; dialog.BackColor = background; dialog.ForeColor = foreground;
                TableLayoutPanel layout = new TableLayoutPanel(); layout.Dock = DockStyle.Fill; layout.Padding = new Padding(10); layout.ColumnCount = 1; layout.RowCount = 3;
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
                DataGridView historyGrid = new DarkDataGridView(); historyGrid.Dock = DockStyle.Fill; historyGrid.ReadOnly = true; historyGrid.AllowUserToAddRows = false; historyGrid.AllowUserToDeleteRows = false;
                historyGrid.AllowUserToResizeRows = false; historyGrid.MultiSelect = false; historyGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; historyGrid.AutoGenerateColumns = false; historyGrid.RowHeadersVisible = false;
                historyGrid.BackgroundColor = surface; historyGrid.GridColor = Color.Black; historyGrid.BorderStyle = BorderStyle.FixedSingle; historyGrid.EnableHeadersVisualStyles = false;
                historyGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(105, 106, 106); historyGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
                historyGrid.DefaultCellStyle.BackColor = surface; historyGrid.DefaultCellStyle.ForeColor = foreground; historyGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(172, 50, 50); historyGrid.DefaultCellStyle.SelectionForeColor = Color.White;
                historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Installed", DataPropertyName = "Installed", Width = 135 });
                historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Voice clip", DataPropertyName = "ClipName", Width = 250 });
                historyGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Replacement WAV", DataPropertyName = "ReplacementFile", Width = 210 });
                historyGrid.DataSource = new BindingList<ReplacementHistoryEntry>(replacementHistory.ToList());
                historyGrid.CellToolTipTextNeeded += delegate(object sender, DataGridViewCellToolTipTextNeededEventArgs e) { if (e.RowIndex >= 0) { ReplacementHistoryEntry h = historyGrid.Rows[e.RowIndex].DataBoundItem as ReplacementHistoryEntry; if (h != null) e.ToolTipText = h.SourceWavPath + "\r\n" + h.TargetReference; } };
                Label help = new Label { Text = replacementHistory.Count == 0 ? "No replacements have been recorded yet." : "Select an entry to load its clip and original WAV path back into the main window.", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = foreground };
                FlowLayoutPanel buttons = new FlowLayoutPanel(); buttons.Dock = DockStyle.Fill; buttons.FlowDirection = FlowDirection.RightToLeft; buttons.WrapContents = false;
                Button closeButton = new Button { Text = "Close", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
                Button useButton = new Button { Text = "Load selected", Width = 130, Height = 30, Enabled = false };
                closeButton.BackColor = Color.FromArgb(105, 106, 106); closeButton.ForeColor = Color.White; closeButton.FlatStyle = FlatStyle.Flat; closeButton.FlatAppearance.BorderColor = Color.Black;
                useButton.BackColor = accent; useButton.ForeColor = Color.Black; useButton.FlatStyle = FlatStyle.Flat; useButton.FlatAppearance.BorderColor = Color.Black;
                historyGrid.SelectionChanged += delegate { useButton.Enabled = historyGrid.SelectedRows.Count > 0; };
                useButton.Click += delegate
                {
                    ReplacementHistoryEntry entry = historyGrid.SelectedRows.Count == 0 ? null : historyGrid.SelectedRows[0].DataBoundItem as ReplacementHistoryEntry;
                    if (entry == null) return;
                    favoritesOnly = false; UpdateFavoritesFilterButton(); searchBox.Text = entry.TargetReference; replacementPath.Text = entry.SourceWavPath;
                    bool clipFound = false;
                    foreach (DataGridViewRow row in clipGrid.Rows)
                    {
                        VoiceClip clip = row.DataBoundItem as VoiceClip;
                        if (clip != null && String.Equals(clip.TargetReference, entry.TargetReference, StringComparison.OrdinalIgnoreCase))
                        { row.Selected = true; if (row.Cells.Count > 0) clipGrid.CurrentCell = row.Cells[0]; clipFound = true; break; }
                    }
                    if (!File.Exists(entry.SourceWavPath)) status.Text = "History loaded, but the old WAV path is missing. Choose the file again before installing.";
                    else if (!clipFound) status.Text = "History loaded. The clip is not in the current catalog; check the selected game folder.";
                    else status.Text = "Loaded history entry. Choose Install replacement to apply it again.";
                    dialog.DialogResult = DialogResult.OK; dialog.Close();
                };
                buttons.Controls.Add(closeButton); buttons.Controls.Add(useButton);
                layout.Controls.Add(historyGrid, 0, 0); layout.Controls.Add(help, 0, 1); layout.Controls.Add(buttons, 0, 2); dialog.Controls.Add(layout);
                dialog.AcceptButton = useButton; dialog.CancelButton = closeButton;
                dialog.ShowDialog(this);
            }
        }

        private void ToggleSelectedFavorite(object sender, EventArgs e)
        {
            VoiceClip selected = SelectedClip(); if (selected == null) { status.Text = "Select a clip to add or remove a favorite."; return; }
            string key = FavoriteKey(selected);
            if (!favoriteClipKeys.Add(key)) favoriteClipKeys.Remove(key);
            try { SaveFavorites(); }
            catch (Exception ex) { status.Text = "Favorite changed for this session, but could not be saved: " + ex.Message; }
            UpdateFavoriteButton(); RefreshClipList();
        }

        private void UpdateFavoriteButton()
        {
            VoiceClip selected = SelectedClip(); bool isFavorite = selected != null && favoriteClipKeys.Contains(FavoriteKey(selected));
            favoriteButton.Text = isFavorite ? "★" : "☆"; favoriteButton.BackColor = isFavorite ? accent : Color.FromArgb(105, 106, 106); favoriteButton.ForeColor = Color.White;
            favoriteButton.Enabled = selected != null;
        }

        private void UpdateFavoritesFilterButton()
        {
            favoritesFilterButton.Text = favoritesOnly ? "★ Favorites" : "All clips";
            favoritesFilterButton.BackColor = favoritesOnly ? accent : Color.FromArgb(105, 106, 106);
            favoritesFilterButton.ForeColor = Color.White;
        }

        private static Control MakePathRow(string label, TextBox box, string buttonText, EventHandler handler)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 3;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, buttonText == null ? 1 : 120));
            Label caption = new Label();
            caption.Text = label;
            caption.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            caption.Dock = DockStyle.Fill;
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(3, 7, 3, 4);
            row.Controls.Add(caption, 0, 0);
            row.Controls.Add(box, 1, 0);
            if (buttonText != null)
            {
                Button button = new Button();
                button.Text = buttonText;
                button.Dock = DockStyle.Fill;
                button.Margin = new Padding(4, 3, 3, 3);
                if (handler != null) button.Click += handler;
                row.Controls.Add(button, 2, 0);
            }
            return row;
        }

        private void LoadVoiceIndex()
        {
            string voiceIndex = Path.Combine(catalogDirectory, "voice-index.tsv");
            string audioIndex = Path.Combine(catalogDirectory, "audio-index.tsv");
            if (!File.Exists(voiceIndex) || !File.Exists(audioIndex)) return;
            using (StreamReader reader = new StreamReader(voiceIndex, Encoding.UTF8))
            {
                reader.ReadLine(); string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split('\t');
                    if (fields.Length < 4) continue;
                    allClips.Add(new VoiceClip { Pack = fields[0], ClipName = fields[1], TargetReference = fields[2], AssetPath = fields[3] });
                }
            }
            using (StreamReader reader = new StreamReader(audioIndex, Encoding.UTF8))
            {
                reader.ReadLine(); string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] f = line.Split('\t'); if (f.Length < 10) continue;
                    long pathId; if (!Int64.TryParse(f[1], out pathId)) continue;
                    int channels, sampleRate, bitsPerSample;
                    Int32.TryParse(f[3], out channels); Int32.TryParse(f[4], out sampleRate); Int32.TryParse(f[5], out bitsPerSample);
                    allAudioAssets.Add(new AudioAsset { SourceFile = f[0], PathId = pathId, ClipName = f[2], Details = f[3] + " ch, " + f[4] + " Hz, " + f[5], ManifestAssetPath = f[8], Channels = channels, SampleRate = sampleRate, BitsPerSample = bitsPerSample, CompressionFormat = f[6] });
                }
            }
            allClips.Sort(delegate(VoiceClip a, VoiceClip b) { return String.Compare(a.ClipName, b.ClipName, StringComparison.OrdinalIgnoreCase); });
            allAudioAssets.Sort(delegate(AudioAsset a, AudioAsset b) { return String.Compare(a.ClipName, b.ClipName, StringComparison.OrdinalIgnoreCase); });
            catalogLoaded = true;
            RefreshClipList();
            if (extractorPanel != null) extractorPanel.RefreshRows();
        }

        private void LoadLocalCatalogs()
        {
            LoadVoiceIndex();
        }

        private static string GetCatalogDirectory(string game)
        {
            string full = Path.GetFullPath(game.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(full.ToLowerInvariant()));
                StringBuilder key = new StringBuilder();
                foreach (byte b in hash) key.Append(b.ToString("x2"));
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioLOB", "catalogs", key.ToString());
            }
        }

        private void StartCatalogGeneration()
        {
            if (catalogProcess != null && !catalogProcess.HasExited) return;
            if (previewExtractProcess != null || previewOutput != null) StopVoicePreview(null);
            string game = gamePath.Text.Trim();
            if (!Directory.Exists(Path.Combine(game, "Data")) || !Directory.Exists(Path.Combine(game, "Bundles")))
            {
                status.Text = "Select the game folder containing both Data and Bundles.";
                return;
            }
            catalogDirectory = GetCatalogDirectory(game);
            Directory.CreateDirectory(catalogDirectory);
            string helper = EnsureAudioHelper();
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = helper; psi.WorkingDirectory = Path.GetDirectoryName(helper); psi.UseShellExecute = false;
            psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.Arguments = "catalog --game-root " + Quote(game) + " --output-dir " + Quote(catalogDirectory);
            status.Text = "Generating sound lists from this local game install...";
            catalogProcess = new Process(); catalogProcess.StartInfo = psi; catalogProcess.EnableRaisingEvents = true;
            catalogProcess.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                if (e.Data != null) BeginInvoke((MethodInvoker)delegate {
                    if (e.Data.StartsWith("PROGRESS:")) status.Text = "Scanning local game audio: " + e.Data.Substring(9).Replace(":", " / ");
                    else if (e.Data.StartsWith("WARNING:")) status.Text = "Some game files could not be indexed; continuing...";
                });
            };
            catalogProcess.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) BeginInvoke((MethodInvoker)delegate { status.Text = e.Data; }); };
            catalogProcess.Exited += delegate { BeginInvoke((MethodInvoker)delegate {
                if (catalogProcess.ExitCode == 0) { allClips.Clear(); allAudioAssets.Clear(); catalogLoaded = false; LoadVoiceIndex(); status.Text = "Generated local lists: " + allClips.Count + " voice lines and " + allAudioAssets.Count + " audio clips."; }
                else status.Text = "Could not generate the sound lists. Confirm the selected game folder and try again.";
            }); };
            try { catalogProcess.Start(); catalogProcess.BeginOutputReadLine(); catalogProcess.BeginErrorReadLine(); }
            catch (Exception ex) { catalogProcess.Dispose(); catalogProcess = null; status.Text = "Could not start local catalog generation: " + ex.Message; }
        }

        private static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }

        private static string EnsureAudioHelper()
        {
            string folder = Path.Combine(Path.GetTempPath(), "AudioLOB"); Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "DoKAudioExtract.exe");
            byte[] bytes; using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DoKSoundSwap.DoKAudioExtract.exe"))
            { if (s == null) throw new FileNotFoundException("Embedded audio helper is missing."); using (MemoryStream m = new MemoryStream()) { s.CopyTo(m); bytes = m.ToArray(); } }
            if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length) File.WriteAllBytes(path, bytes);
            return path;
        }

        private void RefreshClipList()
        {
            string query = searchBox.Text.Trim(); List<SearchFilter> filters; List<string> textTerms = ParseSearch(query, out filters);
            IEnumerable<VoiceClip> matches = allClips.Where(c =>
                (!favoritesOnly || favoriteClipKeys.Contains(FavoriteKey(c))) &&
                textTerms.All(term => c.SearchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) &&
                filters.All(filter => MatchesFilter(c, filter)));
            List<VoiceClip> visible = matches.Take(1000).ToList();
            clipGrid.DataSource = new BindingList<VoiceClip>(visible);
            status.Text = (favoritesOnly ? "Favorites · " : "") + "Showing " + visible.Count + (visible.Count == 1000 ? "+" : "") + " result(s)" + (query.Length > 0 ? " for “" + query + "”" : "") + ". Filters: faction:, unit:, action:, asset:.";
            UpdateFavoriteButton();
            UpdateClipPlaybackButtons();
        }

        private void BrowseGame(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the Deserts of Kharak game folder.";
                if (Directory.Exists(gamePath.Text)) dialog.SelectedPath = gamePath.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) { StopVoicePreview(null); gamePath.Text = dialog.SelectedPath; if (extractorPanel != null) extractorPanel.SetGameFolder(dialog.SelectedPath); allClips.Clear(); allAudioAssets.Clear(); catalogLoaded = false; clipGrid.DataSource = null; StartCatalogGeneration(); }
            }
        }

        private void BrowseReplacement(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose a replacement PCM WAV file";
                dialog.Filter = "PCM WAV audio (*.wav)|*.wav";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) == DialogResult.OK) replacementPath.Text = dialog.FileName;
            }
        }

        private VoiceClip SelectedClip()
        {
            if (clipGrid.SelectedRows.Count == 0) return null;
            return clipGrid.SelectedRows[0].DataBoundItem as VoiceClip;
        }

        private void UpdateClipPlaybackButtons()
        {
            if (playClipButton == null || stopClipButton == null) return;
            playClipButton.Enabled = SelectedClip() != null && previewExtractProcess == null;
            stopClipButton.Enabled = previewExtractProcess != null || previewOutput != null;
        }

        private void PreviewSelectedVoiceClip(object sender, EventArgs e)
        {
            VoiceClip selected = SelectedClip();
            if (selected == null) { status.Text = "Select a voice clip to preview."; return; }
            if (previewOutput != null) StopVoicePreview(null);

            string assetPath = NormalizeAssetPath(selected.AssetPath);
            List<AudioAsset> matches = allAudioAssets.Where(a =>
                String.Equals(a.ClipName, selected.ClipName, StringComparison.OrdinalIgnoreCase) &&
                String.Equals(NormalizeAssetPath(a.ManifestAssetPath), assetPath, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                List<AudioAsset> sameName = allAudioAssets.Where(a => String.Equals(a.ClipName, selected.ClipName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (sameName.Count == 1) matches = sameName;
            }
            if (matches.Count == 0)
            {
                status.Text = "Could not map this voice line to a local AudioClip. Regenerate the local sound lists and try again.";
                return;
            }

            AudioAsset source = matches[0];
            try
            {
                string helper = EnsureAudioHelper();
                previewTempFolder = Path.Combine(Path.GetTempPath(), "AudioLOB", "VoicePreview-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(previewTempFolder);
                lock (previewPathLock) previewExtractedPath = null;
                previewClipName = selected.ClipName;

                ProcessStartInfo psi = new ProcessStartInfo(); psi.FileName = helper; psi.WorkingDirectory = Path.GetDirectoryName(helper);
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.Arguments = "one --game-root " + Quote(gamePath.Text.Trim()) + " --source-file " + Quote(source.SourceFile) + " --output-dir " + Quote(previewTempFolder) + " --path-id " + source.PathId.ToString();
                Process process = new Process(); process.StartInfo = psi; process.EnableRaisingEvents = true; previewExtractProcess = process;
                process.OutputDataReceived += delegate(object outputSender, DataReceivedEventArgs outputEvent)
                {
                    if (outputEvent.Data != null && outputEvent.Data.StartsWith("FILE:", StringComparison.Ordinal))
                    {
                        lock (previewPathLock) previewExtractedPath = outputEvent.Data.Substring(5).Trim();
                    }
                    else if (outputEvent.Data != null && outputEvent.Data.StartsWith("FATAL:", StringComparison.Ordinal))
                    {
                        try { BeginInvoke((MethodInvoker)delegate { if (previewExtractProcess == process) status.Text = "Could not prepare preview: " + outputEvent.Data.Substring(6); }); } catch { }
                    }
                };
                process.ErrorDataReceived += delegate(object errorSender, DataReceivedEventArgs errorEvent)
                {
                    if (errorEvent.Data != null) try { BeginInvoke((MethodInvoker)delegate { if (previewExtractProcess == process) status.Text = "Preparing clip preview..."; }); } catch { }
                };
                process.Exited += delegate
                {
                    try { process.WaitForExit(); } catch { }
                    string extracted; lock (previewPathLock) extracted = previewExtractedPath;
                    int exitCode; try { exitCode = process.ExitCode; } catch { exitCode = -1; }
                    try { BeginInvoke((MethodInvoker)delegate { PreviewExtractionFinished(process, exitCode, extracted, source); }); } catch { process.Dispose(); }
                };
                process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
                status.Text = "Extracting selected voice line for in-tool playback...";
                UpdateClipPlaybackButtons();
            }
            catch (Exception ex) { StopVoicePreview("Preview could not start: " + ex.Message); }
        }

        private static string NormalizeAssetPath(string path)
        {
            return (path ?? "").Replace('\\', '/').TrimStart('/');
        }

        private void PreviewExtractionFinished(Process process, int exitCode, string extractedFile, AudioAsset source)
        {
            process.Dispose();
            if (previewExtractProcess != process) return;
            previewExtractProcess = null;
            if (exitCode != 0 || String.IsNullOrWhiteSpace(extractedFile) || !File.Exists(extractedFile))
            {
                StopVoicePreview("This voice clip could not be extracted for preview. Try regenerating the local sound lists."); return;
            }

            try
            {
                previewReader = OpenNativePreviewReader(extractedFile, source);

                WaveOutEvent player = new WaveOutEvent();
                previewOutput = player;
                previewStoppedHandler = delegate(object playbackSender, StoppedEventArgs args)
                {
                    try { BeginInvoke((MethodInvoker)delegate
                    {
                        if (previewOutput != player) return;
                        StopVoicePreview(args.Exception == null ? "Preview finished." : "Preview stopped because the audio device reported an error: " + args.Exception.Message);
                    }); } catch { }
                };
                player.PlaybackStopped += previewStoppedHandler;
                player.Init(previewReader);
                player.Play();
                status.Text = "Playing game voice line: " + previewClipName;
            }
            catch (Exception ex) { StopVoicePreview("Native playback could not start: " + ex.Message); }
            UpdateClipPlaybackButtons();
        }

        private static WaveStream OpenNativePreviewReader(string path, AudioAsset asset)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            string format = asset == null ? "" : (asset.CompressionFormat ?? "").Trim().ToLowerInvariant();
            // UnityPy returns decoded WAV bytes for many AudioClips even when the
            // serialized Unity compression field says Vorbis. Trust the payload
            // container signature before the source compression metadata/extension.
            if (HasWaveHeader(path)) return new WaveFileReader(path);
            if (HasOggHeader(path)) return new VorbisWaveReader(path);
            bool isPcm = format.Contains("pcm") || format == "0";
            if (isPcm && asset != null && asset.Channels > 0 && asset.SampleRate > 0 && (asset.BitsPerSample == 8 || asset.BitsPerSample == 16))
                return new RawSourceWaveStream(File.OpenRead(path), new WaveFormat(asset.SampleRate, asset.BitsPerSample, asset.Channels));
            throw new NotSupportedException("This game clip's encoded format is not supported for in-tool preview (" + (format.Length == 0 ? extension : format) + ").");
        }

        private static bool HasWaveHeader(string path)
        {
            using (FileStream file = File.OpenRead(path))
            {
                if (file.Length < 12) return false;
                byte[] header = new byte[4]; return file.Read(header, 0, header.Length) == header.Length && Encoding.ASCII.GetString(header) == "RIFF";
            }
        }

        private static bool HasOggHeader(string path)
        {
            using (FileStream file = File.OpenRead(path))
            {
                if (file.Length < 4) return false;
                byte[] header = new byte[4]; return file.Read(header, 0, header.Length) == header.Length && Encoding.ASCII.GetString(header) == "OggS";
            }
        }

        private void StopVoicePreview(string message)
        {
            Process process = previewExtractProcess; previewExtractProcess = null;
            if (process != null)
            {
                try { if (!process.HasExited) process.Kill(); else process.Dispose(); } catch { try { process.Dispose(); } catch { } }
            }
            WaveOutEvent player = previewOutput; previewOutput = null;
            if (player != null)
            {
                try { if (previewStoppedHandler != null) player.PlaybackStopped -= previewStoppedHandler; } catch { }
                previewStoppedHandler = null;
                try { player.Stop(); } catch { }
                try { player.Dispose(); } catch { }
            }
            if (previewReader != null) { try { previewReader.Dispose(); } catch { } previewReader = null; }
            string folder = previewTempFolder; previewTempFolder = null;
            if (!String.IsNullOrEmpty(folder)) try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
            if (!String.IsNullOrEmpty(message) && !IsDisposed) status.Text = message;
            UpdateClipPlaybackButtons();
        }

        private void InstallReplacement(object sender, EventArgs e)
        {
            VoiceClip selected = SelectedClip();
            if (selected == null) { MessageBox.Show(this, "Select a voice clip first.", Text); return; }
            string game = gamePath.Text.Trim();
            string wav = replacementPath.Text.Trim();
            string problem = ValidateInstall(game, selected, wav);
            if (problem != null) { MessageBox.Show(this, problem, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (GameIsRunning()) { MessageBox.Show(this, "Close Deserts of Kharak before installing the replacement.", Text); return; }

            string destination = Path.Combine(game, "BepInEx", "plugins", ProductFolder);
            string marker = Path.Combine(destination, "owner.txt");
            if (Directory.Exists(destination) && (!File.Exists(marker) || File.ReadAllText(marker).Trim() != ProductId))
            {
                MessageBox.Show(this, "A folder already exists at the mod location and is not owned by this tool. It was left untouched:\r\n" + destination, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                Directory.CreateDirectory(destination);
                File.WriteAllText(marker, ProductId, new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(destination, "SoundReplacementPlugin.dll"), ReadResource("DoKSoundSwap.SoundReplacementPlugin.dll"));
                File.Copy(wav, Path.Combine(destination, "replacement.wav"), true);
                string mapping = "target_reference=" + selected.TargetReference + "\r\nreplacement_file=replacement.wav\r\n";
                File.WriteAllText(Path.Combine(destination, "mapping.txt"), mapping, new UTF8Encoding(false));
                status.Text = "Installed: " + selected.ClipName + " will use " + Path.GetFileName(wav) + ". Launch the game to apply it.";
                try { RecordReplacementHistory(selected, wav); }
                catch (Exception ex) { status.Text = "Installed replacement, but could not save its history: " + ex.Message; }
                MessageBox.Show(this, "Replacement installed. The original game bundles were not changed.\r\n\r\nTarget: " + selected.TargetReference + "\r\nMod folder: " + destination, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not install the replacement:\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string ValidateInstall(string game, VoiceClip selected, string wav)
        {
            if (!Directory.Exists(game)) return "The game folder does not exist.";
            if (!File.Exists(Path.Combine(game, "BepInEx", "core", "BepInEx.dll"))) return "BepInEx was not found in this game folder. This first version needs the installed BepInEx loader.";
            if (!File.Exists(Path.Combine(game, "Data", "Managed", "UnityEngine.dll"))) return "This does not look like a Deserts of Kharak install.";
            string bundle = Path.Combine(game, "Bundles", selected.Pack.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(bundle)) return "The selected voice bundle was not found. Choose the matching game install.";
            if (!File.Exists(wav)) return "Choose a replacement WAV file that exists.";
            if (!String.Equals(Path.GetExtension(wav), ".wav", StringComparison.OrdinalIgnoreCase)) return "Choose a .wav file.";
            string formatError;
            if (!ValidatePcmWav(wav, out formatError)) return formatError;
            return null;
        }

        private static bool ValidatePcmWav(string path, out string error)
        {
            error = null;
            try
            {
                using (FileStream file = File.OpenRead(path))
                using (BinaryReader reader = new BinaryReader(file))
                {
                    if (file.Length < 44 || file.Length > 64L * 1024L * 1024L) throw new InvalidDataException("Choose a non-empty WAV file smaller than 64 MB.");
                    if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF") throw new InvalidDataException("Replacement must be a RIFF WAV file.");
                    reader.ReadUInt32();
                    if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE") throw new InvalidDataException("Replacement must be a WAVE file.");
                    int format = 0, channels = 0, rate = 0, bits = 0;
                    bool hasData = false;
                    while (file.Position + 8 <= file.Length)
                    {
                        string chunk = Encoding.ASCII.GetString(reader.ReadBytes(4));
                        uint size = reader.ReadUInt32();
                        long end = file.Position + size;
                        if (end > file.Length) throw new InvalidDataException("WAV data is truncated.");
                        if (chunk == "fmt ")
                        {
                            if (size < 16) throw new InvalidDataException("WAV format chunk is too short.");
                            format = reader.ReadUInt16();
                            channels = reader.ReadUInt16();
                            rate = checked((int)reader.ReadUInt32());
                            reader.ReadUInt32(); reader.ReadUInt16(); bits = reader.ReadUInt16();
                        }
                        else if (chunk == "data" && size > 0) hasData = true;
                        file.Position = end + (size & 1);
                    }
                    if (format != 1) throw new InvalidDataException("Use uncompressed PCM WAV audio.");
                    if (channels < 1 || channels > 2) throw new InvalidDataException("Use mono or stereo WAV audio.");
                    if (bits != 8 && bits != 16) throw new InvalidDataException("Use 8-bit or 16-bit PCM WAV audio.");
                    if (rate < 8000 || rate > 192000) throw new InvalidDataException("WAV sample rate must be 8,000–192,000 Hz.");
                    if (!hasData) throw new InvalidDataException("WAV file has no audio data.");
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        private void UninstallReplacement(object sender, EventArgs e)
        {
            string destination = Path.Combine(gamePath.Text.Trim(), "BepInEx", "plugins", ProductFolder);
            string marker = Path.Combine(destination, "owner.txt");
            if (!File.Exists(marker) || File.ReadAllText(marker).Trim() != ProductId)
            {
                MessageBox.Show(this, "No replacement owned by this tool was found in the selected game folder.", Text);
                return;
            }
            if (GameIsRunning()) { MessageBox.Show(this, "Close Deserts of Kharak before removing the replacement.", Text); return; }
            if (MessageBox.Show(this, "Remove this tool's replacement mod folder? Original game files will remain untouched.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { Directory.Delete(destination, true); status.Text = "Replacement removed."; }
            catch (Exception ex) { MessageBox.Show(this, "Could not remove the replacement:\r\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static bool GameIsRunning()
        {
            return Process.GetProcessesByName("DesertsOfKharak").Length > 0 || Process.GetProcessesByName("DesertsOfKharak64").Length > 0;
        }

        private static byte[] ReadResource(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (stream == null) throw new FileNotFoundException("Embedded plugin file is missing: " + name);
                using (MemoryStream output = new MemoryStream()) { stream.CopyTo(output); return output.ToArray(); }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppDomain.CurrentDomain.AssemblyResolve += ResolveBundledAudioDependency;
            try { Application.Run(new MainForm()); }
            catch (Exception ex) { MessageBox.Show("AudioLOB could not start:\r\n" + ex, "AudioLOB", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static Assembly ResolveBundledAudioDependency(object sender, ResolveEventArgs args)
        {
            string simpleName = new AssemblyName(args.Name).Name;
            string resourceName = "DoKSoundSwap.Dependencies." + simpleName + ".dll";
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null) return null;
                using (MemoryStream buffer = new MemoryStream()) { stream.CopyTo(buffer); return Assembly.Load(buffer.ToArray()); }
            }
        }
    }
}
