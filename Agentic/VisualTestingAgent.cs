using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace SeleniumTestProject.Agentic
{
    /// <summary>
    /// VisualTestingAgent captures screenshots per page navigation and uses the OpenAI
    /// Vision API (via Semantic Kernel) to compare baseline vs execution screenshots.
    ///
    /// Workflow:
    ///   1. Baseline run  — navigate your app and call CaptureBaseline() on each page
    ///   2. Execution run — navigate your app and call CaptureAndAnalyse() on each page
    ///   3. AI compares baseline vs execution and reports visual differences,
    ///      missing/unexpected elements, and error messages
    ///   4. Results are written to an HTML report with side-by-side screenshots
    ///
    /// Output: VisualTesting/{sessionId}/visual_report.html
    /// </summary>
    public class VisualTestingAgent
    {
        private readonly IWebDriver _driver;
        private readonly Kernel _kernel;
        private readonly string _baselineDirectory;
        private readonly string _executionDirectory;
        private readonly string _reportDirectory;
        private readonly List<VisualAnalysisResult> _results = new();

        public VisualTestingAgent(IWebDriver driver, Kernel kernel, string sessionId = "")
        {
            _driver = driver;
            _kernel = kernel;

            var session = string.IsNullOrWhiteSpace(sessionId)
                ? DateTime.Now.ToString("yyyyMMdd_HHmmss")
                : sessionId;

            _reportDirectory = Path.Combine("VisualTesting", session);
            _baselineDirectory = Path.Combine(_reportDirectory, "Baseline");
            _executionDirectory = Path.Combine(_reportDirectory, "Execution");

            Directory.CreateDirectory(_baselineDirectory);
            Directory.CreateDirectory(_executionDirectory);
        }

        // ── Baseline Capture ──────────────────────────────────────────────────

        /// <summary>
        /// Captures a baseline screenshot of the current page.
        /// Call this during your baseline run after each page navigation.
        /// </summary>
        public string CaptureBaseline(string pageName)
        {
            var path = CaptureScreenshot(_baselineDirectory, pageName);
            Console.WriteLine($"[VisualTestingAgent] Baseline captured: {pageName}");
            return path;
        }

        // ── Execution Capture + Analysis ──────────────────────────────────────

        /// <summary>
        /// Captures an execution screenshot and compares it to the baseline using AI.
        /// Call this during your test run after each page navigation.
        /// </summary>
        public async Task<VisualAnalysisResult> CaptureAndAnalyseAsync(string pageName)
        {
            var executionPath = CaptureScreenshot(_executionDirectory, pageName);
            var baselinePath = Path.Combine(_baselineDirectory, $"{SanitizeName(pageName)}.png");

            var result = new VisualAnalysisResult
            {
                PageName = pageName,
                BaselinePath = baselinePath,
                ExecutionPath = executionPath,
                CapturedAt = DateTime.UtcNow
            };

            if (!File.Exists(baselinePath))
            {
                result.Status = VisualStatus.NoBaseline;
                result.Summary = "No baseline screenshot found — run CaptureBaseline() first.";
                Console.WriteLine($"[VisualTestingAgent] No baseline for: {pageName}");
            }
            else
            {
                Console.WriteLine($"[VisualTestingAgent] Analysing: {pageName}...");
                await AnalyseWithAiAsync(result, baselinePath, executionPath);
            }

            _results.Add(result);
            return result;
        }

        // ── AI Analysis ───────────────────────────────────────────────────────

        private async Task AnalyseWithAiAsync(
            VisualAnalysisResult result,
            string baselinePath,
            string executionPath)
        {
            try
            {
                var baselineBytes = await File.ReadAllBytesAsync(baselinePath);
                var executionBytes = await File.ReadAllBytesAsync(executionPath);

                var baselineB64 = Convert.ToBase64String(baselineBytes);
                var executionB64 = Convert.ToBase64String(executionBytes);

                var prompt =
                    "You are an expert QA engineer performing visual regression testing.\n\n" +
                    "You are comparing two screenshots of the same web page:\n" +
                    "  - Image 1: BASELINE (known good state)\n" +
                    "  - Image 2: EXECUTION (current test run)\n\n" +
                    "Analyse the differences and respond ONLY with a valid JSON object matching this structure:\n" +
                    "{\n" +
                    "  \"status\": \"Pass | Fail | Warning\",\n" +
                    "  \"confidenceScore\": 0.95,\n" +
                    "  \"summary\": \"One sentence overall assessment\",\n" +
                    "  \"findings\": [\n" +
                    "    {\n" +
                    "      \"category\": \"Layout | MissingElement | UnexpectedElement | ErrorMessage | ContentChange | AccessibilityIssue\",\n" +
                    "      \"severity\": \"Critical | High | Medium | Low\",\n" +
                    "      \"description\": \"Specific description of the finding\",\n" +
                    "      \"location\": \"Where on the page this was found\"\n" +
                    "    }\n" +
                    "  ]\n" +
                    "}\n\n" +
                    "Rules:\n" +
                    "- status is 'Fail' if there are Critical or High severity findings\n" +
                    "- status is 'Warning' if there are only Medium or Low severity findings\n" +
                    "- status is 'Pass' if pages are visually equivalent\n" +
                    "- confidenceScore is between 0.0 and 1.0\n" +
                    "- Return ONLY the JSON, no explanation or markdown";

                // Use Semantic Kernel with vision-capable model
                var chatHistory = new Microsoft.SemanticKernel.ChatCompletion.ChatHistory();

                var messageContent = new Microsoft.SemanticKernel.ChatMessageContent(
                    Microsoft.SemanticKernel.ChatCompletion.AuthorRole.User, (string?)null);

                messageContent.Items.Add(new Microsoft.SemanticKernel.TextContent(prompt));
                messageContent.Items.Add(new Microsoft.SemanticKernel.ImageContent(new BinaryData(baselineBytes), "image/png"));
                messageContent.Items.Add(new Microsoft.SemanticKernel.ImageContent(new BinaryData(executionBytes), "image/png"));

                chatHistory.Add(messageContent);

                var chatService = _kernel.GetRequiredService<Microsoft.SemanticKernel.ChatCompletion.IChatCompletionService>();
                var responses = await chatService.GetChatMessageContentsAsync(chatHistory);
                var json = responses.LastOrDefault()?.Content?.Trim() ?? "{}";

                if (json.StartsWith("```"))
                {
                    json = string.Join('\n', json.Split('\n').Skip(1));
                    json = json[..json.LastIndexOf("```")].Trim();
                }

                var analysis = JsonSerializer.Deserialize<VisualAnalysisDto>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (analysis != null)
                {
                    result.Status = Enum.TryParse<VisualStatus>(analysis.Status, out var status) ? status : VisualStatus.Warning;
                    result.ConfidenceScore = analysis.ConfidenceScore;
                    result.Summary = analysis.Summary;
                    result.Findings = analysis.Findings?.Select(f => new VisualFinding
                    {
                        Category = f.Category,
                        Severity = f.Severity,
                        Description = f.Description,
                        Location = f.Location
                    }).ToList() ?? new List<VisualFinding>();
                }

                Console.WriteLine($"[VisualTestingAgent] {result.PageName}: {result.Status} " +
                    $"(confidence: {result.ConfidenceScore:P0}, findings: {result.Findings.Count})");
            }
            catch (Exception ex)
            {
                result.Status = VisualStatus.Error;
                result.Summary = $"Analysis failed: {ex.Message}";
                Console.WriteLine($"[VisualTestingAgent] Analysis error for {result.PageName}: {ex.Message}");
            }
        }

        // ── Report Generation ─────────────────────────────────────────────────

        /// <summary>
        /// Generates the HTML visual report from all captured analysis results.
        /// Call this at the end of your test run.
        /// </summary>
        public string GenerateReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html><head><meta charset='UTF-8'><title>Visual Testing Report</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("* { box-sizing: border-box; }");
            sb.AppendLine("body { font-family: -apple-system, sans-serif; margin: 0; background: #f0f0f0; color: #333; }");
            sb.AppendLine(".header { background: #1a1a2e; color: white; padding: 24px 32px; display: flex; justify-content: space-between; align-items: center; }");
            sb.AppendLine(".header h1 { margin: 0; font-size: 22px; }");
            sb.AppendLine(".header-stats { display: flex; gap: 24px; }");
            sb.AppendLine(".stat { text-align: center; }");
            sb.AppendLine(".stat-value { font-size: 28px; font-weight: bold; }");
            sb.AppendLine(".stat-label { font-size: 11px; opacity: 0.7; text-transform: uppercase; }");
            sb.AppendLine(".page-result { background: white; margin: 16px 32px; border-radius: 8px; overflow: hidden; box-shadow: 0 1px 4px rgba(0,0,0,0.1); }");
            sb.AppendLine(".page-header { padding: 16px 20px; display: flex; align-items: center; gap: 12px; border-bottom: 1px solid #eee; }");
            sb.AppendLine(".status-badge { padding: 4px 12px; border-radius: 20px; font-size: 12px; font-weight: bold; }");
            sb.AppendLine(".Pass { background: #d4edda; color: #155724; }");
            sb.AppendLine(".Fail { background: #f8d7da; color: #721c24; }");
            sb.AppendLine(".Warning { background: #fff3cd; color: #856404; }");
            sb.AppendLine(".NoBaseline { background: #e2e3e5; color: #383d41; }");
            sb.AppendLine(".Error { background: #f8d7da; color: #721c24; }");
            sb.AppendLine(".page-name { font-size: 16px; font-weight: 600; flex: 1; }");
            sb.AppendLine(".confidence { font-size: 13px; color: #888; }");
            sb.AppendLine(".screenshots { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; padding: 16px 20px; }");
            sb.AppendLine(".screenshot-panel h4 { margin: 0 0 8px; font-size: 12px; text-transform: uppercase; color: #888; }");
            sb.AppendLine(".screenshot-panel img { width: 100%; border: 1px solid #ddd; border-radius: 4px; }");
            sb.AppendLine(".findings { padding: 0 20px 16px; }");
            sb.AppendLine(".finding { border-left: 4px solid #ddd; padding: 10px 14px; margin-bottom: 8px; border-radius: 0 4px 4px 0; background: #fafafa; }");
            sb.AppendLine(".finding.Critical { border-color: #dc3545; }");
            sb.AppendLine(".finding.High { border-color: #fd7e14; }");
            sb.AppendLine(".finding.Medium { border-color: #ffc107; }");
            sb.AppendLine(".finding.Low { border-color: #28a745; }");
            sb.AppendLine(".finding-header { display: flex; gap: 8px; align-items: center; margin-bottom: 4px; }");
            sb.AppendLine(".finding-category { font-size: 11px; font-weight: bold; text-transform: uppercase; color: #888; }");
            sb.AppendLine(".finding-severity { font-size: 11px; font-weight: bold; padding: 2px 8px; border-radius: 4px; }");
            sb.AppendLine(".finding-severity.Critical { background: #f8d7da; color: #721c24; }");
            sb.AppendLine(".finding-severity.High { background: #ffe5d0; color: #7d3a00; }");
            sb.AppendLine(".finding-severity.Medium { background: #fff3cd; color: #856404; }");
            sb.AppendLine(".finding-severity.Low { background: #d4edda; color: #155724; }");
            sb.AppendLine(".finding-description { font-size: 14px; margin-bottom: 2px; }");
            sb.AppendLine(".finding-location { font-size: 12px; color: #888; font-style: italic; }");
            sb.AppendLine(".summary-text { padding: 0 20px 12px; font-size: 14px; color: #555; }");
            sb.AppendLine(".footer { text-align: center; padding: 24px; font-size: 12px; color: #aaa; }");
            sb.AppendLine("</style></head><body>");

            // Header with summary stats
            var passed = _results.Count(r => r.Status == VisualStatus.Pass);
            var failed = _results.Count(r => r.Status == VisualStatus.Fail);
            var warnings = _results.Count(r => r.Status == VisualStatus.Warning);

            sb.AppendLine("<div class='header'>");
            sb.AppendLine("<div><h1>👁️ Visual Testing Report</h1>");
            sb.AppendLine($"<div style='font-size:13px;opacity:0.7;margin-top:4px'>{DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC · {_results.Count} page(s) analysed</div></div>");
            sb.AppendLine("<div class='header-stats'>");
            sb.AppendLine($"<div class='stat'><div class='stat-value' style='color:#5cb85c'>{passed}</div><div class='stat-label'>Passed</div></div>");
            sb.AppendLine($"<div class='stat'><div class='stat-value' style='color:#d9534f'>{failed}</div><div class='stat-label'>Failed</div></div>");
            sb.AppendLine($"<div class='stat'><div class='stat-value' style='color:#f0ad4e'>{warnings}</div><div class='stat-label'>Warnings</div></div>");
            sb.AppendLine("</div></div>");

            // Page results
            foreach (var result in _results)
            {
                sb.AppendLine("<div class='page-result'>");
                sb.AppendLine("<div class='page-header'>");
                sb.AppendLine($"<div class='status-badge {result.Status}'>{result.Status}</div>");
                sb.AppendLine($"<div class='page-name'>{result.PageName}</div>");
                if (result.ConfidenceScore > 0)
                    sb.AppendLine($"<div class='confidence'>Confidence: {result.ConfidenceScore:P0}</div>");
                sb.AppendLine("</div>");

                if (!string.IsNullOrWhiteSpace(result.Summary))
                    sb.AppendLine($"<div class='summary-text'>{result.Summary}</div>");

                // Screenshots side by side
                var baselineRelative = Path.GetRelativePath(_reportDirectory, result.BaselinePath).Replace("\\", "/");
                var executionRelative = Path.GetRelativePath(_reportDirectory, result.ExecutionPath).Replace("\\", "/");

                sb.AppendLine("<div class='screenshots'>");
                sb.AppendLine("<div class='screenshot-panel'>");
                sb.AppendLine("<h4>Baseline</h4>");
                if (File.Exists(result.BaselinePath))
                    sb.AppendLine($"<img src='{baselineRelative}' alt='Baseline' />");
                else
                    sb.AppendLine("<p style='color:#aaa;font-size:13px'>No baseline available</p>");
                sb.AppendLine("</div>");
                sb.AppendLine("<div class='screenshot-panel'>");
                sb.AppendLine("<h4>Execution</h4>");
                sb.AppendLine($"<img src='{executionRelative}' alt='Execution' />");
                sb.AppendLine("</div>");
                sb.AppendLine("</div>");

                // Findings
                if (result.Findings.Any())
                {
                    sb.AppendLine("<div class='findings'>");
                    foreach (var finding in result.Findings.OrderBy(f => f.Severity))
                    {
                        sb.AppendLine($"<div class='finding {finding.Severity}'>");
                        sb.AppendLine("<div class='finding-header'>");
                        sb.AppendLine($"<span class='finding-category'>{finding.Category}</span>");
                        sb.AppendLine($"<span class='finding-severity {finding.Severity}'>{finding.Severity}</span>");
                        sb.AppendLine("</div>");
                        sb.AppendLine($"<div class='finding-description'>{finding.Description}</div>");
                        if (!string.IsNullOrWhiteSpace(finding.Location))
                            sb.AppendLine($"<div class='finding-location'>📍 {finding.Location}</div>");
                        sb.AppendLine("</div>");
                    }
                    sb.AppendLine("</div>");
                }

                sb.AppendLine("</div>");
            }

            sb.AppendLine("<div class='footer'>Generated by VisualTestingAgent · SeleniumTestProject</div>");
            sb.AppendLine("</body></html>");

            var reportPath = Path.Combine(_reportDirectory, "visual_report.html");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Console.WriteLine($"[VisualTestingAgent] Report generated: {reportPath}");
            return reportPath;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private string CaptureScreenshot(string directory, string pageName)
        {
            var fileName = $"{SanitizeName(pageName)}.png";
            var filePath = Path.Combine(directory, fileName);

            if (_driver is ITakesScreenshot ss)
                ss.GetScreenshot().SaveAsFile(filePath);

            return filePath;
        }

        private string SanitizeName(string name) =>
            string.Join("_", name.Split(Path.GetInvalidFileNameChars()))
                  .Replace(" ", "_")
                  .ToLower();

        // ── DTOs ──────────────────────────────────────────────────────────────

        private class VisualAnalysisDto
        {
            public string Status { get; set; } = "Warning";
            public double ConfidenceScore { get; set; }
            public string Summary { get; set; } = string.Empty;
            public List<FindingDto>? Findings { get; set; }
        }

        private class FindingDto
        {
            public string Category { get; set; } = string.Empty;
            public string Severity { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public string Location { get; set; } = string.Empty;
        }
    }

    // ── Public model classes ──────────────────────────────────────────────────

    public class VisualAnalysisResult
    {
        public string PageName { get; set; } = string.Empty;
        public string BaselinePath { get; set; } = string.Empty;
        public string ExecutionPath { get; set; } = string.Empty;
        public VisualStatus Status { get; set; } = VisualStatus.Warning;
        public double ConfidenceScore { get; set; }
        public string Summary { get; set; } = string.Empty;
        public List<VisualFinding> Findings { get; set; } = new();
        public DateTime CapturedAt { get; set; }
    }

    public class VisualFinding
    {
        public string Category { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
    }

    public enum VisualStatus
    {
        Pass,
        Fail,
        Warning,
        NoBaseline,
        Error
    }
}