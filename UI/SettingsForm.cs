using MillboxAgent.Models;
using MillboxAgent.Services;
using Microsoft.WindowsAPICodePack.Dialogs;

namespace MillboxAgent.UI
{
    public class SettingsForm : Form
    {
        private readonly SettingsService _settingsService;
        private readonly Action _onSave;

        // Controls
        private TextBox txtWatchFolder = null!;
        private Button btnBrowse = null!;
        private NumericUpDown numPort = null!;
        private CheckBox chkAutoStart = null!;
        private CheckBox chkNotifications = null!;
        private TextBox txtAllowedOrigins = null!;
        private Button btnSave = null!;
        private Button btnCancel = null!;
        private Label lblStatus = null!;

        public SettingsForm(SettingsService settingsService, Action onSave)
        {
            _settingsService = settingsService;
            _onSave = onSave;
            InitializeComponent();
            LoadCurrentSettings();
        }

        private void InitializeComponent()
        {
            this.Text = "LabguruCamAgent — Settings";
            this.Size = new Size(700, 500);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(245, 247, 250);

            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20)
            };

            int y = 20;

            // ── Title ───────────────────────────────────────────────
            var lblTitle = new Label
            {
                Text = "⚙️  LabguruCamAgent Settings",
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 60, 120),
                Location = new Point(20, y),
                AutoSize = true
            };
            panel.Controls.Add(lblTitle);
            y += 45;

            // ── Watch Folder ─────────────────────────────────────────
            panel.Controls.Add(MakeLabel("Millbox Watch Folder Path:", y));
            y += 22;

            txtWatchFolder = new TextBox
            {
                Location = new Point(20, y),
                Width = 600,
                Font = new Font("Segoe UI", 9),
                PlaceholderText = "e.g. C:\\MillboxWatchFolder"
            };
            panel.Controls.Add(txtWatchFolder);

            btnBrowse = new Button
            {
                Text = "Browse...",
                Location = new Point(400, y - 2),
                Width = 90,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 100, 200),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9)
            };
            btnBrowse.FlatAppearance.BorderSize = 0;
            btnBrowse.Click += BrowseFolder;
            // Hide the browse button per UI preference
            btnBrowse.Visible = false;
            panel.Controls.Add(btnBrowse);
            y += 45;

            // ── API Port ──────────────────────────────────────────────
            var lblPort = MakeLabel("Local API Port:", y);
            panel.Controls.Add(lblPort);
            y += 22;

            numPort = new NumericUpDown
            {
                Location = new Point(20, y),
                Width = 100,
                Minimum = 1024,
                Maximum = 65535,
                Font = new Font("Segoe UI", 9)
            };
            // Hide port controls from UI
            numPort.Visible = false;
            lblPort.Visible = false;
            panel.Controls.Add(numPort);

            var lblPortInfo = new Label
            {
                Text = "(Angular LMS will POST to http://localhost:{port}/api/job)",
                Location = new Point(130, y + 4),
                AutoSize = true,
                Font = new Font("Segoe UI", 8),
                ForeColor = Color.Gray
            };
            lblPortInfo.Visible = false;
            panel.Controls.Add(lblPortInfo);
            y += 45;

            // ── Allowed Origins ───────────────────────────────────────
            var lblOrigins = MakeLabel("Allowed CORS Origins (comma-separated, * = all):", y);
            panel.Controls.Add(lblOrigins);
            y += 22;

            txtAllowedOrigins = new TextBox
            {
                Location = new Point(20, y),
                Width = 470,
                Font = new Font("Segoe UI", 9),
                PlaceholderText = "* or https://yourlms.com,http://localhost:4200"
            };
            // Hide allowed origins field per UI preference
            txtAllowedOrigins.Visible = false;
            lblOrigins.Visible = false;
            panel.Controls.Add(txtAllowedOrigins);
            y += 45;

            // ── Checkboxes ────────────────────────────────────────────
            chkAutoStart = new CheckBox
            {
                Text = "Start automatically with Windows",
                Location = new Point(20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9)
            };
            panel.Controls.Add(chkAutoStart);
            y += 30;

            chkNotifications = new CheckBox
            {
                Text = "Show Windows notifications when jobs are received",
                Location = new Point(20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9)
            };
            panel.Controls.Add(chkNotifications);
            y += 45;

            // ── Status label ──────────────────────────────────────────
            lblStatus = new Label
            {
                Location = new Point(20, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.Green
            };
            panel.Controls.Add(lblStatus);

            // ── Buttons ───────────────────────────────────────────────
            btnSave = new Button
            {
                Text = "Save & Restart API",
                Location = new Point(300, y - 4),
                Width = 140,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 150, 80),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += SaveSettings;
            panel.Controls.Add(btnSave);

            btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(450, y - 4),
                Width = 80,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(200, 60, 60),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9)
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => this.Close();
            panel.Controls.Add(btnCancel);

            this.Controls.Add(panel);
        }

        private Label MakeLabel(string text, int y) => new Label
        {
            Text = text,
            Location = new Point(20, y),
            AutoSize = true,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 50, 80)
        };

        private void LoadCurrentSettings()
        {
            var s = _settingsService.Current;
            txtWatchFolder.Text = s.WatchFolderPath;
            numPort.Value = s.ApiPort;
            chkAutoStart.Checked = s.AutoStartWithWindows;
            chkNotifications.Checked = s.ShowNotifications;
            txtAllowedOrigins.Text = s.AllowedOrigins;
        }

        private void BrowseFolder(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select Millbox Watch Folder",
                UseDescriptionForTitle = true,
                SelectedPath = txtWatchFolder.Text
            };
            if (dialog.ShowDialog() == DialogResult.OK)
                txtWatchFolder.Text = dialog.SelectedPath;
        }

        private void SaveSettings(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtWatchFolder.Text))
            {
                lblStatus.ForeColor = Color.Red;
                lblStatus.Text = "⚠ Watch folder path is required.";
                return;
            }

            if (!Directory.Exists(txtWatchFolder.Text))
            {
                lblStatus.ForeColor = Color.OrangeRed;
                lblStatus.Text = "⚠ Watch folder path does not exist.";
                return;
            }

            var settings = new AppSettings
            {
                WatchFolderPath = txtWatchFolder.Text.Trim(),
                ApiPort = (int)numPort.Value,
                AutoStartWithWindows = chkAutoStart.Checked,
                ShowNotifications = chkNotifications.Checked,
                AllowedOrigins = string.IsNullOrWhiteSpace(txtAllowedOrigins.Text) ? "*" : txtAllowedOrigins.Text.Trim()
            };

            _settingsService.Save(settings);
            _settingsService.SetAutoStart(settings.AutoStartWithWindows);

            lblStatus.ForeColor = Color.Green;
            lblStatus.Text = "✅ Settings saved!";

            _onSave?.Invoke(); // Restart API server with new port

            Task.Delay(1500).ContinueWith(_ => this.Invoke(this.Close));
        }
    }
}
