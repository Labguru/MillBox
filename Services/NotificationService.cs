namespace MillboxAgent.Services
{
    public class NotificationService
    {
        public void ShowJobReceived(string caseId, string patientName)
        {
            try
            {
                // Use WinForms balloon tip via tray icon (compatible with all Windows versions)
                TrayApplicationContext.ShowBalloon(
                    "Millbox Job Received",
                    $"Case: {caseId}\nPatient: {patientName}\nDownloading & processing...",
                    ToolTipIcon.Info,
                    4000
                );
            }
            catch { /* Notifications are non-critical */ }
        }

        public void ShowJobComplete(string caseId, int fileCount)
        {
            try
            {
                TrayApplicationContext.ShowBalloon(
                    "✅ Millbox Job Ready",
                    $"Case {caseId} sent to watch folder.\n{fileCount} file(s) written.",
                    ToolTipIcon.Info,
                    5000
                );
            }
            catch { }
        }

        public void ShowError(string caseId, string error)
        {
            try
            {
                TrayApplicationContext.ShowBalloon(
                    "❌ Millbox Job Failed",
                    $"Case {caseId}: {error}",
                    ToolTipIcon.Error,
                    6000
                );
            }
            catch { }
        }
    }
}
