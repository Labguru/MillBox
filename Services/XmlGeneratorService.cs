using MillboxAgent.Models;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace MillboxAgent.Services
{
    public class XmlGeneratorService
    {
        /// <summary>
        /// Generates a FileHub_metadata XML file for each restoration in the job.
        /// Matches the exact format Millbox expects based on the sample XML.
        /// 
        /// Output filename format: {CaseId}_---_{PatientName}_{Date}-{ToothNumber}-{Object}_cad_stl.xml
        /// Example: DG2210995_---_Kalyani_Jadhav_2026-04-22-26-crown_cad_stl.xml
        /// </summary>
        public List<string> GenerateXmlFiles(JobPayload job, string watchFolderPath)
        {
            var generatedFiles = new List<string>();

            foreach (var restoration in job.Restorations)
            {
                var xml = BuildXml(restoration);
                var fileName = BuildFileName(job, restoration);
                var filePath = Path.Combine(watchFolderPath, fileName);

                File.WriteAllText(filePath, xml);
                generatedFiles.Add(filePath);

                LogService.Log($"XML created: {fileName}");
            }

            return generatedFiles;
        }

        /// <summary>
        /// Generate an XML metadata file for a single STL file.
        /// Output filename: {stlFileName}.stl.xmll (saved into watchFolderPath)
        /// Attempts to match a Restoration from the job by checking the restoration.Object
        /// or ToothNumber against the STL filename; falls back to the first restoration if none match.
        /// </summary>
        public string GenerateXmlForStl(string stlFilePath, JobPayload job, string watchFolderPath)
        {
            var stlName = Path.GetFileNameWithoutExtension(stlFilePath);

            // Find a matching restoration by extracting tooth number from the STL filename.
            // Example filename: "C:\AutoMillFiles\mill_10_A2-26-crown_cad.stl" -> tooth = 26
            Restoration? match = null;
            int? toothFromName = null;
            try
            {
                // Look for a tooth number pattern that follows a hyphen, e.g. -16- or -20-21 (will pick 20)
                var m = System.Text.RegularExpressions.Regex.Match(stlName, "-(\\d{1,3})(?=[-_.]|$)", System.Text.RegularExpressions.RegexOptions.Compiled);
                if (m.Success && int.TryParse(m.Groups[1].Value, out var t))
                    toothFromName = t;
            }
            catch { /* ignore regex errors, fallback to previous matching */ }

            if (job?.Restorations != null && toothFromName.HasValue)
            {
                var toothNum = toothFromName.Value;
                // Match restorations where ToothNumber contains the tooth or a range includes it
                match = job.Restorations.FirstOrDefault(r =>
                {
                    if (string.IsNullOrWhiteSpace(r.ToothNumber))
                        return false;

                    // Split on common separators
                    var parts = r.ToothNumber.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var p0 in parts)
                    {
                        var part = p0.Trim();
                        if (part.Contains('-'))
                        {
                            var bounds = part.Split('-', StringSplitOptions.RemoveEmptyEntries);
                            if (bounds.Length == 2 && int.TryParse(bounds[0], out var a) && int.TryParse(bounds[1], out var b))
                            {
                                var min = Math.Min(a, b);
                                var max = Math.Max(a, b);
                                if (toothNum >= min && toothNum <= max)
                                    return true;
                            }
                        }
                        else if (int.TryParse(part, out var single) && single == toothNum)
                        {
                            return true;
                        }
                    }
                    return false;
                });

                // If no tooth match, try matching by object keywords in filename as fallback
                if (match == null)
                {
                    var lowerName = stlName.ToLowerInvariant();
                    match = job.Restorations.FirstOrDefault(r =>
                        (!string.IsNullOrEmpty(r.Object) && lowerName.Contains(r.Object.ToLowerInvariant())));
                }
            }
            else if (job?.Restorations != null)
            {
                // Fallback: try to match by object or tooth string contained in filename
                var lowerName = stlName.ToLowerInvariant();
                match = job.Restorations.FirstOrDefault(r =>
                    (!string.IsNullOrEmpty(r.Object) && lowerName.Contains(r.Object.ToLowerInvariant())) ||
                    (!string.IsNullOrEmpty(r.ToothNumber) && lowerName.Contains(r.ToothNumber.ToLowerInvariant())));
            }

            if (match == null && job?.Restorations != null && job.Restorations.Count > 0)
                match = job.Restorations[0];

            // Build a minimal metadata XML similar to BuildXml
            var settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                Encoding = System.Text.Encoding.UTF8,
                OmitXmlDeclaration = false
            };

            //using var sw = new StringWriter();
            using var sw = new Utf8StringWriter();
            using var writer = XmlWriter.Create(sw, settings);

            writer.WriteStartDocument();
            writer.WriteStartElement("FileHub_metadata");
            writer.WriteAttributeString("Version", "3");

            if (match != null)
            {
                writer.WriteStartElement("Object");
                writer.WriteAttributeString("value", match.Object);
                writer.WriteEndElement();

                writer.WriteStartElement("ObjectID");
                writer.WriteAttributeString("value", match.ObjectId.ToString());
                writer.WriteEndElement();

                writer.WriteStartElement("Material");
                writer.WriteAttributeString("value", match.Material);
                writer.WriteEndElement();

                writer.WriteStartElement("MaterialCode");
                writer.WriteAttributeString("value", match.MaterialCode);
                writer.WriteEndElement();

                writer.WriteStartElement("Color");
                writer.WriteAttributeString("value", match.Color);
                writer.WriteEndElement();
            }

            writer.WriteEndElement(); // FileHub_metadata
            writer.WriteEndDocument();
            writer.Flush();

            var xmlFileName = stlName + ".stl.xmll";
            var filePath = Path.Combine(watchFolderPath, xmlFileName);
            File.WriteAllText(filePath, sw.ToString());
            LogService.Log($"XML created for STL: {xmlFileName}");

            return filePath;
        }

        private string BuildXml(Restoration restoration)
        {
            var settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                Encoding = System.Text.Encoding.UTF8,
                OmitXmlDeclaration = false
            };

            using var sw = new StringWriter();
            using var writer = XmlWriter.Create(sw, settings);

            writer.WriteStartDocument();
            writer.WriteStartElement("FileHub_metadata");
            writer.WriteAttributeString("Version", "3");

            // Object (restoration type)
            writer.WriteStartElement("Object");
            writer.WriteAttributeString("value", restoration.Object);
            writer.WriteEndElement();

            // ObjectID
            writer.WriteStartElement("ObjectID");
            writer.WriteAttributeString("value", restoration.ObjectId.ToString());
            writer.WriteEndElement();

            // Material
            writer.WriteStartElement("Material");
            writer.WriteAttributeString("value", restoration.Material);
            writer.WriteEndElement();

            // MaterialCode
            writer.WriteStartElement("MaterialCode");
            writer.WriteAttributeString("value", restoration.MaterialCode);
            writer.WriteEndElement();

            // Color / Shade
            writer.WriteStartElement("Color");
            writer.WriteAttributeString("value", restoration.Color);
            writer.WriteEndElement();

            writer.WriteEndElement(); // FileHub_metadata
            writer.WriteEndDocument();
            writer.Flush();

            return sw.ToString();
        }

        /// <summary>
        /// Builds the output filename matching Millbox naming convention:
        /// {CaseId}_---_{PatientName}_{Date}-{Tooth}-{ObjectShort}_cad_stl.xml
        /// </summary>
        private string BuildFileName(JobPayload job, Restoration restoration)
        {
            // Sanitize patient name: spaces → underscores
            var safeName = job.PatientName.Trim().Replace(" ", "_");

            // Short object type for filename (e.g. "Full Contour Crown" → "crown")
            var shortObject = restoration.Object.Split(' ').Last().ToLower();

            // Date in yyyy-MM-dd
            var date = string.IsNullOrEmpty(job.Date)
                ? DateTime.UtcNow.ToString("yyyy-MM-dd")
                : job.Date;

            return $"{job.CaseId}_---_{safeName}_{date}-{restoration.ToothNumber}-{shortObject}_cad_stl.xml";
        }
    }

    public class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
    }
}
