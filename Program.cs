using MillboxAgent;

// Single instance check — prevent multiple tray apps
var mutexName = "MillboxAgent_SingleInstance";
using var mutex = new Mutex(true, mutexName, out bool isNew);

if (!isNew)
{
    MessageBox.Show(
        "Millbox Agent is already running.\nCheck the system tray (bottom-right of taskbar).",
        "Already Running",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information
    );
    return;
}

Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
Application.SetHighDpiMode(HighDpiMode.SystemAware);

Application.Run(new TrayApplicationContext());
