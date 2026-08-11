using System.IO;
using Newtonsoft.Json;
using MillboxAgent.Models;

namespace MillboxAgent.Services
{
    public class SettingsService
    {
        private static readonly string ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MillboxAgent",
            "settings.json"
        );

        private AppSettings _settings;

        public SettingsService()
        {
            _settings = Load();
        }

        public AppSettings Current => _settings;

        public AppSettings Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath);
                    _settings = JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
                }
                else
                {
                    _settings = new AppSettings();
                }
            }
            catch
            {
                _settings = new AppSettings();
            }
            return _settings;
        }

        public void Save(AppSettings settings)
        {
            _settings = settings;
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(settings, Formatting.Indented));
        }

        public void SetAutoStart(bool enable)
        {
            const string appName = "MillboxAgent";
            string exePath = Application.ExecutablePath;

            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);

            if (enable)
                key?.SetValue(appName, $"\"{exePath}\"");
            else
                key?.DeleteValue(appName, false);
        }
    }
}
