using System.IO;

namespace MillboxAgent.Services
{
    public static class LogService
    {
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MillboxAgent",
            "agent.log"
        );

        private static readonly object _lock = new();

        public static event Action<string>? OnLogAdded;

        public static void Log(string message)
        {
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";

            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                    File.AppendAllText(LogPath, line + Environment.NewLine);
                }
                catch { }
            }

            OnLogAdded?.Invoke(line);
        }

        public static string[] GetRecentLogs(int count = 100)
        {
            try
            {
                if (!File.Exists(LogPath)) return Array.Empty<string>();
                var lines = File.ReadAllLines(LogPath);
                return lines.Skip(Math.Max(0, lines.Length - count)).ToArray();
            }
            catch { return Array.Empty<string>(); }
        }

        public static void ClearLogs()
        {
            try { File.WriteAllText(LogPath, string.Empty); }
            catch { }
        }
    }
}
