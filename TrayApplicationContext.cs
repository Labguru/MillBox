using MillboxAgent.Services;
using MillboxAgent.UI;

namespace MillboxAgent
{
    public class TrayApplicationContext : ApplicationContext
    {
        private static NotifyIcon? _trayIcon;

        private readonly SettingsService _settings;
        private readonly ApiServer _apiServer;
        private readonly NotificationService _notifier;

        private SettingsForm? _settingsForm;
        private LogsForm? _logsForm;

        public TrayApplicationContext()
        {
            _settings = new SettingsService();
            _notifier = new NotificationService();
            _apiServer = new ApiServer(
                _settings,
                new XmlGeneratorService(),
                new FileDownloadService(),
                _notifier
            );

            InitTrayIcon();
            StartApi();
        }

        private void InitTrayIcon()
        {
            var menu = new ContextMenuStrip();

            // Header (non-clickable label)
            var header = new ToolStripMenuItem("🦷 LabguruCamAgent")
            {
                Enabled = false,
                Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());

            // Status
            var lblPort = new ToolStripMenuItem($"API: http://localhost:{_settings.Current.ApiPort}")
            {
                Enabled = false,
                ForeColor = Color.Green,
                Font = new Font("Segoe UI", 8)
            };
            menu.Items.Add(lblPort);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("⚙️  Settings", null, OpenSettings);
            menu.Items.Add("📋  View Logs", null, OpenLogs);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("❌  Exit", null, ExitApp);

            _trayIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application, // Replace with custom .ico in production
                Text = "LabguruCamAgent — Running",
                ContextMenuStrip = menu,
                Visible = true
            };

            _trayIcon.DoubleClick += OpenSettings;
        }

        private void StartApi()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_settings.Current.WatchFolderPath))
                {
                    // First run — prompt user to set watch folder
                    MessageBox.Show(
                        "Welcome to Millbox Agent!\n\nPlease configure your Millbox Watch Folder path in Settings before sending jobs.",
                        "Millbox Agent — First Run",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                    OpenSettings(null, EventArgs.Empty);
                }

                _apiServer.Start();
            }
            catch (Exception ex)
            {
                LogService.Log($"Failed to start API: {ex.Message}");
                MessageBox.Show(
                    $"Failed to start API server: {ex.Message}\n\nTry changing the port in Settings.",
                    "Millbox Agent Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void OpenSettings(object? sender, EventArgs e)
        {
            if (_settingsForm == null || _settingsForm.IsDisposed)
            {
                _settingsForm = new SettingsForm(_settings, () => _apiServer.Restart());
            }
            _settingsForm.Show();
            _settingsForm.BringToFront();
        }

        private void OpenLogs(object? sender, EventArgs e)
        {
            if (_logsForm == null || _logsForm.IsDisposed)
                _logsForm = new LogsForm();
            _logsForm.Show();
            _logsForm.BringToFront();
        }

        private void ExitApp(object? sender, EventArgs e)
        {
            _apiServer.Stop();
            _trayIcon!.Visible = false;
            _trayIcon.Dispose();
            Application.Exit();
        }

        /// <summary>Called by NotificationService — static access to tray icon balloon</summary>
        public static void ShowBalloon(string title, string message, ToolTipIcon icon, int timeout)
        {
            _trayIcon?.ShowBalloonTip(timeout, title, message, icon);
        }
    }
}
