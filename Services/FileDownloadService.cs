using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using MillboxAgent.Models;

namespace MillboxAgent.Services
{
    public class FileDownloadService
    {
        /// <summary>
        /// Downloads the file from the given URL (HTTP/HTTPS/Azure Blob/FTP),
        /// extracts STL files if ZIP, and saves them to the watch folder.
        /// Returns list of files written.
        /// </summary>
        public async Task<List<string>> DownloadAndSaveStlFilesAsync(string fileUrl, string watchFolderPath)
        {
            var writtenFiles = new List<string>();

            LogService.Log($"Downloading file from: {fileUrl}");

            // Download file to a temp location
            var tempFile = Path.Combine(Path.GetTempPath(), $"millbox_{Guid.NewGuid()}_{Path.GetFileName(new Uri(fileUrl).AbsolutePath)}");

            await DownloadFileAsync(fileUrl, tempFile);
            LogService.Log($"Downloaded to temp: {tempFile}");

            // Ensure watch folder exists (use default if not provided)
            var targetWatchFolder = string.IsNullOrWhiteSpace(watchFolderPath)
                ? @"C:\AutoMillFiles"
                : watchFolderPath;

            if (!Directory.Exists(targetWatchFolder))
            {
                Directory.CreateDirectory(targetWatchFolder);
                LogService.Log($"Created watch folder: {targetWatchFolder}");
            }

            // Check if it's a ZIP
            if (IsZipFile(tempFile))
            {
                LogService.Log("Detected ZIP file — extracting STL and constructionInfo files...");
                writtenFiles = ExtractStlAndConstructionInfoFromZip(tempFile, targetWatchFolder);
            }
            else
            {
                var extension = Path.GetExtension(tempFile) ?? string.Empty;

                // Single STL file - only keep if filename contains one of the desired keywords
                if (extension.Equals(".stl", StringComparison.OrdinalIgnoreCase) || IsStlFile(tempFile))
                {
                    var fileName = Path.GetFileName(tempFile);
                    var nameNoExt = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
                    //var keywords = new[] { "crown", "bridge", "coping", "framework", "bar", "abutment", "waxup" };
                    var keywords = new[] { "_cad" };

                    if (keywords.Any(k => nameNoExt.Contains(k)))
                    {
                        var destPath = Path.Combine(targetWatchFolder, fileName);
                        File.Copy(tempFile, destPath, overwrite: true);
                        writtenFiles.Add(destPath);
                        LogService.Log($"STL saved: {destPath}");
                    }
                    else
                    {
                        LogService.Log($"Downloaded STL '{fileName}' does not match required keywords; skipping.");
                    }
                }
                // Single constructionInfo file — copy it as well
                else if (extension.Equals(".constructioninfo", StringComparison.OrdinalIgnoreCase))
                {
                    var fileName = Path.GetFileName(tempFile);
                    var destPath = Path.Combine(targetWatchFolder, fileName);
                    File.Copy(tempFile, destPath, overwrite: true);
                    writtenFiles.Add(destPath);
                    LogService.Log($"constructionInfo saved: {destPath}");
                }
                else
                {
                    throw new InvalidOperationException($"Unsupported file type. Expected .stl, .constructionInfo or .zip. Got: {Path.GetExtension(tempFile)}");
                }
            }

            // Cleanup temp
            TryDelete(tempFile);

            return writtenFiles;
        }

        // ─── Download Strategies ──────────────────────────────────────────────

        private async Task DownloadFileAsync(string url, string destPath)
        {
            if (url.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("ftps://", StringComparison.OrdinalIgnoreCase))
            {
                await DownloadFtpAsync(url, destPath);
            }
            else
            {
                // HTTP / HTTPS / Azure Blob SAS URL
                await DownloadHttpAsync(url, destPath);
            }
        }

        private async Task DownloadHttpAsync(string url, string destPath)
        {
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(10);

            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = File.Create(destPath);
            await stream.CopyToAsync(fileStream);
        }

        private async Task DownloadFtpAsync(string url, string destPath)
        {
            var uri = new Uri(url);

            var request = (FtpWebRequest)WebRequest.Create(uri);
            request.Method = WebRequestMethods.Ftp.DownloadFile;
            request.UsePassive = true;
            request.UseBinary = true;
            request.KeepAlive = false;

            // Extract credentials from URL if present: ftp://user:pass@host/path
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':');
                request.Credentials = new NetworkCredential(
                    parts[0],
                    parts.Length > 1 ? parts[1] : string.Empty
                );
            }
            else
            {
                request.Credentials = new NetworkCredential("anonymous", "anonymous");
            }

            using var response = (FtpWebResponse)await Task.Factory.FromAsync(
                request.BeginGetResponse, request.EndGetResponse, null);
            await using var ftpStream = response.GetResponseStream();
            await using var fileStream = File.Create(destPath);
            await ftpStream.CopyToAsync(fileStream);
        }

        // ─── ZIP Extraction ───────────────────────────────────────────────────

        private List<string> ExtractStlAndConstructionInfoFromZip(string zipPath, string watchFolderPath)
        {
            var written = new List<string>();

            using var archive = ZipFile.OpenRead(zipPath);

            var stlEntries = archive.Entries
                .Where(e => e.Name.EndsWith(".stl", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var constructionEntries = archive.Entries
                .Where(e => e.Name.EndsWith(".constructioninfo", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (stlEntries.Count == 0 && constructionEntries.Count == 0)
                throw new InvalidOperationException("No .stl or .constructionInfo files found inside the ZIP archive.");

            // Only extract STL files that match the desired keywords
            //var keywords = new[] { "crown", "bridge", "coping", "framework", "bar", "abutment", "waxup" };
            var keywords = new[] { "_cad" };

            var matchedStlEntries = stlEntries
                .Where(e => keywords.Any(k => Path.GetFileNameWithoutExtension(e.Name).ToLowerInvariant().Contains(k)))
                .ToList();

            if (matchedStlEntries.Count == 0)
            {
                LogService.Log("ZIP contains STL files but none match required keywords; skipping extraction.");
                return written; // empty
            }

            // Extract matched STL files
            foreach (var entry in matchedStlEntries)
            {
                // Flatten directory structure — save all matched STLs directly to watch folder
                var destPath = Path.Combine(watchFolderPath, entry.Name);
                entry.ExtractToFile(destPath, overwrite: true);
                written.Add(destPath);
                LogService.Log($"Extracted STL: {entry.Name}");
            }

            // Extract constructionInfo files as well (alongside the matched STLs)
            if (constructionEntries.Count > 0)
            {
                foreach (var entry in constructionEntries)
                {
                    var destPath = Path.Combine(watchFolderPath, entry.Name);
                    entry.ExtractToFile(destPath, overwrite: true);
                    written.Add(destPath);
                    LogService.Log($"Extracted constructionInfo: {entry.Name}");
                }
            }

            return written;
        }

        // ─── Helpers ──────────────────────────────────────────────────────────

        private bool IsZipFile(string path)
        {
            try
            {
                // Check ZIP magic bytes: PK (0x50 0x4B)
                using var fs = File.OpenRead(path);
                var header = new byte[4];
                fs.Read(header, 0, 4);
                return header[0] == 0x50 && header[1] == 0x4B;
            }
            catch { return false; }
        }

        private bool IsStlFile(string path)
        {
            // STL files start with "solid" (ASCII) or binary header
            try
            {
                using var fs = File.OpenRead(path);
                var header = new byte[5];
                fs.Read(header, 0, 5);
                var text = System.Text.Encoding.ASCII.GetString(header);
                return text.Equals("solid", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { /* ignore cleanup errors */ }
        }
    }
}