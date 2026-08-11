using System.Collections.Generic;

namespace MillboxAgent.Models
{
    /// <summary>
    /// Payload sent from Angular LMS to the tray app
    /// </summary>
    public class JobPayload
    {
        /// <summary>Unique Case / Job ID from LMS e.g. "DG2210995"</summary>
        public string CaseId { get; set; } = string.Empty;

        /// <summary>Patient full name e.g. "Kalyani Jadhav"</summary>
        public string PatientName { get; set; } = string.Empty;

        /// <summary>Referring doctor / lab name</summary>
        public string DoctorName { get; set; } = string.Empty;

        /// <summary>Lab / sender name</summary>
        public string LabName { get; set; } = string.Empty;

        /// <summary>Case creation or due date (ISO 8601) e.g. "2026-04-22"</summary>
        public string Date { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd");

        /// <summary>List of restorations in this case</summary>
        public List<Restoration> Restorations { get; set; } = new();

        /// <summary>
        /// URL to download the STL or ZIP file.
        /// Supports: Azure Blob URLs, FTP URLs (ftp://...), HTTP/HTTPS URLs
        /// </summary>
        public string FileUrl { get; set; } = string.Empty;
    }

    public class Restoration
    {
        /// <summary>
        /// Restoration type label — maps to XML Object value
        /// e.g. "Full Contour Crown", "Bridge", "Inlay", "Veneer"
        /// </summary>
        public string Object { get; set; } = string.Empty;

        /// <summary>
        /// Numeric ID for the object type — maps to XML ObjectID value
        /// e.g. 9 = Full Contour Crown
        /// Common IDs: 1=Inlay, 2=Onlay, 3=Veneer, 9=Crown, 10=Bridge
        /// </summary>
        public int ObjectId { get; set; }

        /// <summary>
        /// Material name — maps to XML Material value
        /// e.g. "Zirconium", "PMMA", "Wax", "Composite"
        /// </summary>
        public string Material { get; set; } = string.Empty;

        /// <summary>
        /// Short material code — maps to XML MaterialCode value
        /// e.g. "zr" = Zirconium, "pmma", "wax", "comp"
        /// </summary>
        public string MaterialCode { get; set; } = string.Empty;

        /// <summary>
        /// Shade / color — maps to XML Color value
        /// e.g. "A1", "A2", "B2", "BL"
        /// </summary>
        public string Color { get; set; } = string.Empty;

        /// <summary>
        /// Tooth number(s) — e.g. "26" or "14-16" for bridge
        /// </summary>
        public string ToothNumber { get; set; } = string.Empty;
    }

    /// <summary>Standard API response wrapper</summary>
    public class ApiResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? JobId { get; set; }
        public List<string>? FilesWritten { get; set; }
    }

    /// <summary>Settings saved to local config file</summary>
    public class AppSettings
    {
        public string WatchFolderPath { get; set; } = "C:\\AutoMillFiles";
        public int ApiPort { get; set; } = 5001;
        public bool AutoStartWithWindows { get; set; } = true;
        public bool ShowNotifications { get; set; } = true;
        public string AllowedOrigins { get; set; } = "*";
    }
}
