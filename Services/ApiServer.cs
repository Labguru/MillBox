using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using MillboxAgent.Models;
using MillboxAgent.Services;

namespace MillboxAgent.Services
{
    /// <summary>
    /// Lightweight HTTP server running on localhost:{port}
    /// Receives job payloads from Angular LMS and processes them.
    /// 
    /// Endpoints:
    ///   POST /api/job       → Submit a new milling job
    ///   GET  /api/status    → Health check / current config info
    ///   GET  /api/logs      → Recent log entries
    /// </summary>
    public class ApiServer
    {
        private HttpListener? _listener;
        private Task? _listenerTask;
        private CancellationTokenSource _cts = new();

        private readonly SettingsService _settings;
        private readonly XmlGeneratorService _xmlGenerator;
        private readonly FileDownloadService _fileDownloader;
        private readonly NotificationService _notifier;

        public ApiServer(
            SettingsService settings,
            XmlGeneratorService xmlGenerator,
            FileDownloadService fileDownloader,
            NotificationService notifier)
        {
            _settings = settings;
            _xmlGenerator = xmlGenerator;
            _fileDownloader = fileDownloader;
            _notifier = notifier;
        }

        public void Start()
        {
            var port = _settings.Current.ApiPort;
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://localhost:{port}/");
            _listener.Start();

            _cts = new CancellationTokenSource();
            _listenerTask = Task.Run(() => ListenLoop(_cts.Token));

            LogService.Log($"API server started on http://localhost:{port}/");
        }

        public void Stop()
        {
            _cts.Cancel();
            _listener?.Stop();
            LogService.Log("API server stopped.");
        }

        public void Restart()
        {
            Stop();
            Thread.Sleep(500);
            Start();
        }

        private async Task ListenLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var context = await _listener!.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(context), ct);
                }
                catch (HttpListenerException) { break; }
                catch (Exception ex) { LogService.Log($"Listener error: {ex.Message}"); }
            }
        }

        private async Task HandleRequest(HttpListenerContext context)
        {
            var req = context.Request;
            var res = context.Response;

            // CORS headers — allow Angular dev server and production origins
            var allowedOrigins = _settings.Current.AllowedOrigins;
            res.Headers.Add("Access-Control-Allow-Origin", allowedOrigins);
            res.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
            res.Headers.Add("Access-Control-Allow-Headers", "Content-Type, Authorization");

            // Preflight
            if (req.HttpMethod == "OPTIONS")
            {
                res.StatusCode = 204;
                res.Close();
                return;
            }

            try
            {
                var path = req.Url?.AbsolutePath.TrimEnd('/').ToLower() ?? "/";

                if (req.HttpMethod == "POST" && path == "/api/job")
                    await HandleJobAsync(req, res);
                else if (req.HttpMethod == "GET" && path == "/api/status")
                    await HandleStatusAsync(res);
                else if (req.HttpMethod == "GET" && path == "/api/logs")
                    await HandleLogsAsync(res);
                else
                {
                    await WriteJsonAsync(res, 404, new ApiResponse
                    {
                        Success = false,
                        Message = $"Unknown endpoint: {path}"
                    });
                }
            }
            catch (Exception ex)
            {
                LogService.Log($"Request error: {ex.Message}");
                await WriteJsonAsync(res, 500, new ApiResponse
                {
                    Success = false,
                    Message = $"Internal error: {ex.Message}"
                });
            }
        }

        // ─── POST /api/job ────────────────────────────────────────────────────

        private async Task HandleJobAsync(HttpListenerRequest req, HttpListenerResponse res)
        {
            // Read body
            using var reader = new StreamReader(req.InputStream, req.ContentEncoding);
            var body = await reader.ReadToEndAsync();

            JobPayload? job;
            try
            {
                job = JsonConvert.DeserializeObject<JobPayload>(body);
                if (job == null) throw new Exception("Empty payload");
            }
            catch (Exception ex)
            {
                await WriteJsonAsync(res, 400, new ApiResponse
                {
                    Success = false,
                    Message = $"Invalid JSON payload: {ex.Message}"
                });
                return;
            }

            // Validate
            var validationError = ValidateJob(job);
            if (validationError != null)
            {
                await WriteJsonAsync(res, 400, new ApiResponse
                {
                    Success = false,
                    Message = validationError
                });
                return;
            }

            var watchFolder = _settings.Current.WatchFolderPath;

            // Ensure watch folder exists — attempt to create if missing
            if (string.IsNullOrWhiteSpace(watchFolder))
            {
                await WriteJsonAsync(res, 500, new ApiResponse
                {
                    Success = false,
                    Message = "Watch folder is not configured. Please set a valid path in Settings."
                });
                return;
            }

            if (!Directory.Exists(watchFolder))
            {
                try
                {
                    Directory.CreateDirectory(watchFolder);
                    LogService.Log($"Created missing watch folder: {watchFolder}");
                }
                catch (Exception ex)
                {
                    await WriteJsonAsync(res, 500, new ApiResponse
                    {
                        Success = false,
                        Message = $"Failed to create watch folder: {watchFolder}. Error: {ex.Message}"
                    });
                    return;
                }
            }

            LogService.Log($"Job received: {job.CaseId} | Patient: {job.PatientName} | Restorations: {job.Restorations.Count}");

            // Show Windows notification
            if (_settings.Current.ShowNotifications)
                _notifier.ShowJobReceived(job.CaseId, job.PatientName);

            var allFiles = new List<string>();

            // 1. Download & save STL files first
            var stlFiles = await _fileDownloader.DownloadAndSaveStlFilesAsync(job.FileUrl, watchFolder);
            allFiles.AddRange(stlFiles);

            // 2. Filter STL files by required keywords
            //var keywords = new[] { "crown", "bridge", "coping", "framework", "bar", "abutment", "waxup", "Inlay" };
            var keywords = new[] { "_cad" };
            var matchedStls = stlFiles
                .Where(p => keywords.Any(k => Path.GetFileName(p).ToLowerInvariant().Contains(k)))
                .ToList();

            if (matchedStls.Count == 0)
            {
                await WriteJsonAsync(res, 400, new ApiResponse
                {
                    Success = false,
                    Message = "stl not found"
                });

                // Cleanup any extracted STL files that don't match? (leave as-is)
                LogService.Log($"Job {job.CaseId} failed: no matching STL files found.");
                return;
            }

            // 3. Generate XML files for each matched STL (XML filename will be {stlname}.stl.xmll)
            var xmlFiles = new List<string>();
            foreach (var stl in matchedStls)
            {
                var xmlPath = _xmlGenerator.GenerateXmlForStl(stl, job, watchFolder);
                xmlFiles.Add(xmlPath);
                allFiles.Add(xmlPath);
            }

            LogService.Log($"Job {job.CaseId} completed. Files written: {allFiles.Count}");

            // Notify completion
            if (_settings.Current.ShowNotifications)
                _notifier.ShowJobComplete(job.CaseId, allFiles.Count);

            await WriteJsonAsync(res, 200, new ApiResponse
            {
                Success = true,
                Message = $"Job {job.CaseId} processed successfully.",
                JobId = job.CaseId,
                FilesWritten = allFiles.Select(Path.GetFileName).ToList()!
            });
        }

        // ─── GET /api/status ──────────────────────────────────────────────────

        private async Task HandleStatusAsync(HttpListenerResponse res)
        {
            var cfg = _settings.Current;
            var status = new
            {
                Status = "running",
                Version = "1.0.0",
                Port = cfg.ApiPort,
                WatchFolder = cfg.WatchFolderPath,
                WatchFolderExists = Directory.Exists(cfg.WatchFolderPath),
                Time = DateTime.Now.ToString("o")
            };
            await WriteJsonAsync(res, 200, status);
        }

        // ─── GET /api/logs ────────────────────────────────────────────────────

        private async Task HandleLogsAsync(HttpListenerResponse res)
        {
            var logs = LogService.GetRecentLogs(200);
            await WriteJsonAsync(res, 200, new { Logs = logs });
        }

        // ─── Helpers ──────────────────────────────────────────────────────────

        private string? ValidateJob(JobPayload job)
        {
            if (string.IsNullOrWhiteSpace(job.CaseId))
                return "CaseId is required.";
            if (string.IsNullOrWhiteSpace(job.PatientName))
                return "PatientName is required.";
            if (string.IsNullOrWhiteSpace(job.FileUrl))
                return "FileUrl is required.";
            if (job.Restorations == null || job.Restorations.Count == 0)
                return "At least one Restoration is required.";
            return null;
        }

        private async Task WriteJsonAsync(HttpListenerResponse res, int statusCode, object data)
        {
            var json = JsonConvert.SerializeObject(data, Formatting.Indented);
            var buffer = Encoding.UTF8.GetBytes(json);
            res.StatusCode = statusCode;
            res.ContentType = "application/json";
            res.ContentLength64 = buffer.Length;
            await res.OutputStream.WriteAsync(buffer);
            res.OutputStream.Close();
        }
    }
}
