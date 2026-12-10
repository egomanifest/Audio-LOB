using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace DoKSoundSwap
{
    internal sealed class VoiceClip
    {
        public string Pack { get; set; }
        public string ClipName { get; set; }
        public string TargetReference { get; set; }
        public string AssetPath { get; set; }
        public string SearchText { get { return Pack + " " + ClipName + " " + TargetReference; } }
    }

    internal sealed class AudioAsset
    {
        public string SourceFile { get; set; }
        public long PathId { get; set; }
        public string ClipName { get; set; }
        public string Details { get; set; }
        public string SearchText { get { return SourceFile + " " + ClipName + " " + Details; } }
    }

    internal sealed class AudioExtractorForm : Form
    {
        private readonly string gameFolder;
        private readonly List<AudioAsset> allAssets = new List<AudioAsset>();
        private readonly TextBox search = new TextBox();
        private readonly TextBox output = new TextBox();
        private readonly DataGridView grid = new DataGridView();
        private readonly Label state = new Label();
        private readonly Button oneButton = new Button();
        private readonly Button bundleButton = new Button();
        private Process activeProcess;

        public AudioExtractorForm(string initialGameFolder, List<AudioAsset> catalog)
        {
            gameFolder = initialGameFolder;
            Text = "Audio(LOB) — Audio Extractor";
            ClientSize = new System.Drawing.Size(740, 700);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(24, 27, 32);
            ForeColor = Color.FromArgb(231, 235, 240);
            SetWindowIcon();
            Build();
            allAssets.AddRange(catalog);
            search.TextChanged += delegate { RefreshRows(); };
            FormClosing += delegate { if (activeProcess != null && !activeProcess.HasExited) activeProcess.Kill(); };
            output.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DoK Audio Extracts");
            state.Text = allAssets.Count + " audio clips indexed. Select one clip or extract every AudioClip from the selected asset file.";
        }

        private void Build()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill; root.Padding = new Padding(10); root.ColumnCount = 1; root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.Controls.Add(MakeRow("Find audio clips", search, null), 0, 0);
            grid.Dock = DockStyle.Fill; grid.ReadOnly = true; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false; grid.MultiSelect = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.AutoGenerateColumns = false; grid.RowHeadersVisible = false;
            grid.Columns.Add(Column("Clip", "ClipName", 210)); grid.Columns.Add(Column("Asset file", "SourceFile", 365)); grid.Columns.Add(Column("Path ID", "PathId", 75)); grid.Columns.Add(Column("Format", "Details", 160));
            grid.BackgroundColor = Color.FromArgb(34, 39, 46); grid.GridColor = Color.FromArgb(55, 62, 72); grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(45, 52, 61); grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(231, 235, 240);
            grid.DefaultCellStyle.BackColor = Color.FromArgb(34, 39, 46); grid.DefaultCellStyle.ForeColor = Color.FromArgb(231, 235, 240); grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(32, 83, 60); grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(223, 255, 235);
            root.Controls.Add(grid, 0, 1);
            root.Controls.Add(MakeRow("Save extracts to", output, "Browse..."), 0, 2);
            FlowLayoutPanel actions = new FlowLayoutPanel(); actions.Dock = DockStyle.Fill; actions.WrapContents = false;
            oneButton.Text = "Extract selected clip"; oneButton.Width = 180; oneButton.BackColor = Color.FromArgb(83, 220, 145); oneButton.ForeColor = Color.FromArgb(17, 29, 23); oneButton.FlatStyle = FlatStyle.Flat; oneButton.Click += delegate { StartExtract(false); };
            bundleButton.Text = "Extract all from this asset"; bundleButton.Width = 210; bundleButton.Click += delegate { StartExtract(true); };
            actions.Controls.Add(oneButton); actions.Controls.Add(bundleButton); root.Controls.Add(actions, 0, 3);
            state.Dock = DockStyle.Fill; state.Padding = new Padding(4); root.Controls.Add(state, 0, 4);
            Controls.Add(root);
            foreach (Control c in root.Controls) { if (c is TableLayoutPanel) foreach (Control d in c.Controls) Style(d); else Style(c); }
        }

        private static void Style(Control c)
        {
            if (c is TextBox) { c.BackColor = Color.FromArgb(34, 39, 46); c.ForeColor = Color.FromArgb(231, 235, 240); }
            if (c is Button) { c.BackColor = Color.FromArgb(48, 57, 68); c.ForeColor = Color.FromArgb(231, 235, 240); ((Button)c).FlatStyle = FlatStyle.Flat; }
        }

        private void SetWindowIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DoKSoundSwap.AudioLOB.ico"))
            {
                if (stream != null) Icon = new Icon(stream);
            }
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

        private void RefreshRows()
        {
            string q = search.Text.Trim(); IEnumerable<AudioAsset> rows = allAssets;
            if (q.Length > 0) rows = rows.Where(a => a.SearchText.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            grid.DataSource = new BindingList<AudioAsset>(rows.Take(1500).ToList());
            if (activeProcess == null) state.Text = "Showing up to 1,500 of " + allAssets.Count + " clips. Search by clip name or asset file.";
        }

        private void StartExtract(bool wholeAsset)
        {
            AudioAsset asset = grid.SelectedRows.Count == 0 ? null : grid.SelectedRows[0].DataBoundItem as AudioAsset;
            if (asset == null) { MessageBox.Show(this, "Select an audio clip first.", Text); return; }
            if (!Directory.Exists(gameFolder)) { MessageBox.Show(this, "Choose a valid game folder in the main window first.", Text); return; }
            if (String.IsNullOrWhiteSpace(output.Text)) { MessageBox.Show(this, "Choose an output folder.", Text); return; }
            try { Directory.CreateDirectory(output.Text); }
            catch (Exception ex) { MessageBox.Show(this, "Could not create output folder: " + ex.Message, Text); return; }
            string helper = EnsureHelper();
            ProcessStartInfo psi = new ProcessStartInfo(); psi.FileName = helper; psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.Arguments = (wholeAsset ? "bundle" : "one") + " --game-root " + Quote(gameFolder) + " --source-file " + Quote(asset.SourceFile) + " --output-dir " + Quote(output.Text);
            if (!wholeAsset) psi.Arguments += " --path-id " + asset.PathId;
            psi.WorkingDirectory = Path.GetDirectoryName(helper);
            oneButton.Enabled = false; bundleButton.Enabled = false; state.Text = "Extracting...";
            activeProcess = new Process(); activeProcess.StartInfo = psi; activeProcess.EnableRaisingEvents = true;
            activeProcess.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) BeginInvoke((MethodInvoker)delegate { UpdateProgress(e.Data); }); };
            activeProcess.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) BeginInvoke((MethodInvoker)delegate { state.Text = e.Data; }); };
            activeProcess.Exited += delegate { BeginInvoke((MethodInvoker)delegate { oneButton.Enabled = true; bundleButton.Enabled = true; if (state.Text.StartsWith("Extracting")) state.Text = activeProcess.ExitCode == 0 ? "Extraction complete." : "Extraction ended with errors. See the output folder for completed files."; }); };
            activeProcess.Start(); activeProcess.BeginOutputReadLine(); activeProcess.BeginErrorReadLine();
        }

        private void UpdateProgress(string line)
        {
            if (line.StartsWith("PROGRESS:")) state.Text = "Extracting asset clips: " + line.Substring(9).Replace(":", " / ");
            else if (line.StartsWith("DONE:")) state.Text = "Extraction complete. " + line.Substring(5).Replace(":", " clip(s), ") + " issue(s).";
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
        private readonly TextBox replacementPath = new TextBox();
        private readonly DataGridView clipGrid = new DataGridView();
        private readonly Label status = new Label();
        private readonly Button installButton = new Button();
        private readonly Button uninstallButton = new Button();
        private readonly Color background = Color.FromArgb(24, 27, 32);
        private readonly Color surface = Color.FromArgb(34, 39, 46);
        private readonly Color foreground = Color.FromArgb(231, 235, 240);
        private readonly Color accent = Color.FromArgb(83, 220, 145);
        private Process catalogProcess;
        private string catalogDirectory;
        private bool catalogLoaded;

        public MainForm()
        {
            Text = "Audio(LOB)";
            ClientSize = new System.Drawing.Size(760, 760);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = background;
            ForeColor = foreground;
            SetWindowIcon();
            StartPosition = FormStartPosition.CenterScreen;
            gamePath.Text = @"C:\Program Files (x86)\Steam\steamapps\common\Deserts of Kharak";
            catalogDirectory = GetCatalogDirectory(gamePath.Text);
            BuildLayout();
            Shown += delegate { LoadLocalCatalogs(); if (!catalogLoaded) StartCatalogGeneration(); };
            status.Text = "Search for a voice clip, choose a PCM WAV replacement, then install the reversible mod.";
        }

        private void BuildLayout()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.Padding = new Padding(10);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            Controls.Add(root);

            MenuStrip menu = new MenuStrip();
            menu.BackColor = surface;
            menu.ForeColor = accent;
            ToolStripMenuItem toolsMenu = new ToolStripMenuItem("Tools");
            ToolStripMenuItem extractItem = new ToolStripMenuItem("Audio extractor...");
            extractItem.Click += delegate {
                if (!catalogLoaded) { MessageBox.Show(this, "Build the local sound list first.", Text); return; }
                using (AudioExtractorForm form = new AudioExtractorForm(gamePath.Text, allAudioAssets)) form.ShowDialog(this);
            };
            toolsMenu.DropDownItems.Add(extractItem);
            ToolStripMenuItem rebuildItem = new ToolStripMenuItem("Regenerate local sound lists");
            rebuildItem.Click += delegate { StartCatalogGeneration(); };
            toolsMenu.DropDownItems.Add(rebuildItem);
            menu.Items.Add(toolsMenu);
            MainMenuStrip = menu;
            Controls.Add(menu);
            menu.BringToFront();
            menu.Dock = DockStyle.Top;

            root.Controls.Add(MakePathRow("Game folder", gamePath, "Browse...", BrowseGame), 0, 0);
            root.Controls.Add(MakePathRow("Find a voice clip", searchBox, null, null), 0, 1);
            searchBox.TextChanged += delegate { RefreshClipList(); };

            clipGrid.Dock = DockStyle.Fill;
            clipGrid.BackgroundColor = surface;
            clipGrid.GridColor = Color.FromArgb(55, 62, 72);
            clipGrid.ForeColor = foreground;
            clipGrid.EnableHeadersVisualStyles = false;
            clipGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(45, 52, 61);
            clipGrid.ColumnHeadersDefaultCellStyle.ForeColor = foreground;
            clipGrid.DefaultCellStyle.BackColor = surface;
            clipGrid.DefaultCellStyle.ForeColor = foreground;
            clipGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(50, 83, 112);
            clipGrid.DefaultCellStyle.SelectionForeColor = Color.White;
            clipGrid.ReadOnly = true;
            clipGrid.AllowUserToAddRows = false;
            clipGrid.AllowUserToDeleteRows = false;
            clipGrid.AllowUserToResizeRows = false;
            clipGrid.MultiSelect = false;
            clipGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            clipGrid.AutoGenerateColumns = false;
            clipGrid.RowHeadersVisible = false;
            clipGrid.Columns.Add(MakeColumn("Voice pack", "Pack", 110));
            clipGrid.Columns.Add(MakeColumn("Clip name", "ClipName", 310));
            clipGrid.Columns.Add(MakeColumn("Game clip reference", "TargetReference", 380));
            clipGrid.Columns.Add(MakeColumn("Bundled asset", "AssetPath", 600));
            root.Controls.Add(clipGrid, 0, 2);

            root.Controls.Add(MakePathRow("Replacement WAV", replacementPath, "Choose WAV...", BrowseReplacement), 0, 3);

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Fill;
            bottom.FlowDirection = FlowDirection.LeftToRight;
            bottom.WrapContents = true;
            installButton.Text = "Install replacement";
            installButton.Width = 160;
            installButton.Height = 30;
            installButton.BackColor = accent;
            installButton.ForeColor = Color.FromArgb(17, 29, 23);
            installButton.Click += InstallReplacement;
            uninstallButton.Text = "Remove replacement";
            uninstallButton.Width = 160;
            uninstallButton.Height = 30;
            uninstallButton.Click += UninstallReplacement;
            status.AutoSize = false;
            status.Width = 720;
            status.Height = 56;
            status.Padding = new Padding(8, 4, 0, 0);
            bottom.Controls.Add(installButton);
            bottom.Controls.Add(uninstallButton);
            bottom.Controls.Add(status);
            root.Controls.Add(bottom, 0, 4);

            Label footer = new Label();
            footer.Text = "Made by EgoManifest";
            footer.Dock = DockStyle.Bottom;
            footer.Height = 18;
            footer.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            footer.ForeColor = accent;
            footer.Font = new System.Drawing.Font("Segoe UI", 8F);
            Controls.Add(footer);
            ApplyTheme(this);
            footer.ForeColor = accent;
            status.ForeColor = accent;
        }

        private void ApplyTheme(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is TextBox) { control.BackColor = surface; control.ForeColor = foreground; }
                else if (control is Button) {
                    if (control == installButton) { control.BackColor = accent; control.ForeColor = Color.FromArgb(17, 29, 23); }
                    else { control.BackColor = Color.FromArgb(48, 57, 68); control.ForeColor = foreground; }
                    ((Button)control).FlatStyle = FlatStyle.Flat;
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

        private static DataGridViewTextBoxColumn MakeColumn(string title, string property, int width)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.HeaderText = title;
            column.DataPropertyName = property;
            column.Width = width;
            column.SortMode = DataGridViewColumnSortMode.Automatic;
            return column;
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
                    allAudioAssets.Add(new AudioAsset { SourceFile = f[0], PathId = pathId, ClipName = f[2], Details = f[3] + " ch, " + f[4] + " Hz, " + f[5] });
                }
            }
            allClips.Sort(delegate(VoiceClip a, VoiceClip b) { return String.Compare(a.ClipName, b.ClipName, StringComparison.OrdinalIgnoreCase); });
            allAudioAssets.Sort(delegate(AudioAsset a, AudioAsset b) { return String.Compare(a.ClipName, b.ClipName, StringComparison.OrdinalIgnoreCase); });
            catalogLoaded = true;
            RefreshClipList();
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
            string query = searchBox.Text.Trim();
            IEnumerable<VoiceClip> matches = allClips;
            if (query.Length > 0)
                matches = allClips.Where(c => c.SearchText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            List<VoiceClip> visible = matches.Take(1000).ToList();
            clipGrid.DataSource = new BindingList<VoiceClip>(visible);
            status.Text = query.Length == 0
                ? "Showing the first 1,000 of " + allClips.Count + " voice clips. Type to narrow the list."
                : "Showing " + visible.Count + " result(s) for “" + query + "” (maximum 1,000).";
        }

        private void BrowseGame(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the Deserts of Kharak game folder.";
                if (Directory.Exists(gamePath.Text)) dialog.SelectedPath = gamePath.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) { gamePath.Text = dialog.SelectedPath; allClips.Clear(); allAudioAssets.Clear(); catalogLoaded = false; clipGrid.DataSource = null; StartCatalogGeneration(); }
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
            try { Application.Run(new MainForm()); }
            catch (Exception ex) { MessageBox.Show("Audio(LOB) could not start:\r\n" + ex, "Audio(LOB)", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}

