using MillboxAgent.Services;

namespace MillboxAgent.UI
{
    public class LogsForm : Form
    {
        private ListBox lstLogs = null!;
        private Button btnClear = null!;
        private Button btnRefresh = null!;

        public LogsForm()
        {
            InitializeComponent();
            LoadLogs();

            // Live update as logs come in
            LogService.OnLogAdded += line =>
            {
                if (lstLogs.IsHandleCreated)
                    lstLogs.Invoke(() =>
                    {
                        lstLogs.Items.Add(line);
                        lstLogs.TopIndex = lstLogs.Items.Count - 1;
                    });
            };
        }

        private void InitializeComponent()
        {
            this.Text = "LabguruCamAgent — Activity Log";
            this.Size = new Size(750, 450);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(20, 20, 30);

            lstLogs = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 15, 25),
                ForeColor = Color.FromArgb(100, 220, 120),
                Font = new Font("Consolas", 9),
                BorderStyle = BorderStyle.None,
                HorizontalScrollbar = true
            };
            this.Controls.Add(lstLogs);

            var toolbar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 45,
                BackColor = Color.FromArgb(30, 30, 45),
                Padding = new Padding(10, 7, 10, 7)
            };

            btnRefresh = new Button
            {
                Text = "Refresh",
                Width = 90,
                Height = 30,
                Location = new Point(10, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 100, 200),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => LoadLogs();
            toolbar.Controls.Add(btnRefresh);

            btnClear = new Button
            {
                Text = "Clear Logs",
                Width = 90,
                Height = 30,
                Location = new Point(110, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(180, 60, 60),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9)
            };
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += (s, e) => { LogService.ClearLogs(); lstLogs.Items.Clear(); };
            toolbar.Controls.Add(btnClear);

            this.Controls.Add(toolbar);
        }

        private void LoadLogs()
        {
            lstLogs.Items.Clear();
            foreach (var line in LogService.GetRecentLogs(500))
                lstLogs.Items.Add(line);
            if (lstLogs.Items.Count > 0)
                lstLogs.TopIndex = lstLogs.Items.Count - 1;
        }
    }
}
