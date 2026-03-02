using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace SeleniumTestProject.Agentic
{
    /// <summary>
    /// WizardReconAgent performs a reconnaissance run through a multi-step wizard workflow.
    /// 
    /// For each step it:
    ///   1. Takes a screenshot
    ///   2. Captures all fields, options, dropdowns, radios, and checkboxes
    ///   3. Writes a JSON metadata file
    ///   4. Generates an HTML summary report with screenshots + metadata side by side
    ///
    /// Use the recon output to design targeted TestGoal configs for WizardExecutor.
    /// </summary>
    public class WizardReconAgent
    {
        private readonly IWebDriver _driver;
        private readonly string _outputDirectory;

        public WizardReconAgent(IWebDriver driver, string outputDirectory = "WizardRecon")
        {
            _driver = driver;
            _outputDirectory = outputDirectory;
            Directory.CreateDirectory(outputDirectory);
        }

        /// <summary>
        /// Runs a full recon pass through the wizard.
        /// Navigates each step using random valid data, capturing screenshots and metadata.
        /// </summary>
        public async Task<WizardReconResult> RunAsync(WizardConfig config)
        {
            Console.WriteLine($"[WizardReconAgent] Starting recon for: {config.BaseUrl}");

            var result = new WizardReconResult
            {
                BaseUrl = config.BaseUrl,
                ReconDirectory = _outputDirectory,
                StartedAt = DateTime.UtcNow
            };

            // ── Step 1: Navigate to start URL ─────────────────────────────────
            _driver.Navigate().GoToUrl(config.BaseUrl);
            await Task.Delay(2000);

            // ── Step 2: Capture pre-login page if there is one ────────────────
            // (e.g. login page itself is worth capturing as step 0)
            if (config.LoginCredentials != null)
            {
                Console.WriteLine("[WizardReconAgent] Capturing login page...");
                var loginStep = CaptureStep(0);
                result.Steps.Add(loginStep);
                SaveScreenshot(0, "00_Login");
                SaveStepMetadata(loginStep);

                Console.WriteLine("[WizardReconAgent] Logging in...");
                await PerformLoginAsync(config);
                await Task.Delay(2500);

                Console.WriteLine($"[WizardReconAgent] Post-login URL: {_driver.Url}");
            }
            else if (!string.IsNullOrWhiteSpace(config.WizardStartUrl))
            {
                // No login — navigate directly to wizard start
                _driver.Navigate().GoToUrl(config.WizardStartUrl);
                await Task.Delay(2000);
            }

            // ── Step 3: Walk through each wizard step ─────────────────────────
            int stepNumber = 1;
            bool hasNextStep = true;

            while (hasNextStep && stepNumber <= config.MaxSteps)
            {
                Console.WriteLine($"[WizardReconAgent] Capturing step {stepNumber} — URL: {_driver.Url}");

                var stepRecon = CaptureStep(stepNumber);
                result.Steps.Add(stepRecon);

                SaveScreenshot(stepNumber, stepRecon.Title);
                SaveStepMetadata(stepRecon);

                hasNextStep = await AdvanceStepAsync(stepRecon, config);
                await Task.Delay(2000);
                stepNumber++;
            }

            result.CompletedAt = DateTime.UtcNow;

            // ── Step 4: Generate HTML summary report ──────────────────────────
            var reportPath = GenerateHtmlReport(result);
            result.HtmlReportPath = reportPath;

            Console.WriteLine($"[WizardReconAgent] Recon complete — {result.Steps.Count} step(s) captured.");
            Console.WriteLine($"[WizardReconAgent] Report: {reportPath}");

            return result;
        }

        private WizardStepRecon CaptureStep(int stepNumber)
        {
            var step = new WizardStepRecon
            {
                StepNumber = stepNumber,
                Title = GetPageTitle(),
                Url = _driver.Url,
                Fields = new List<ReconField>()
            };

            // Capture all form fields and their available options
            step.Fields.AddRange(CaptureInputs());
            step.Fields.AddRange(CaptureSelects());
            step.Fields.AddRange(CaptureRadios());
            step.Fields.AddRange(CaptureCheckboxes());
            step.Fields.AddRange(CaptureTextareas());

            // Capture navigation buttons
            step.Buttons = CaptureButtons();

            Console.WriteLine($"  → '{step.Title}' — {step.Fields.Count} field(s), {step.Buttons.Count} button(s)");

            return step;
        }

        private string GetPageTitle()
        {
            // Try common wizard step title selectors before falling back to page title
            var selectors = new[]
            {
                "h1", "h2", ".wizard-title", ".step-title",
                "[class*='wizard'] h2", "[class*='step'] h1",
                ".form-title", ".page-title"
            };

            foreach (var sel in selectors)
            {
                try
                {
                    var el = _driver.FindElement(By.CssSelector(sel));
                    if (!string.IsNullOrWhiteSpace(el.Text))
                        return el.Text.Trim();
                }
                catch { }
            }

            return _driver.Title;
        }

        private List<ReconField> CaptureInputs()
        {
            var fields = new List<ReconField>();
            var inputs = _driver.FindElements(By.CssSelector(
                "input:not([type='hidden']):not([type='radio']):not([type='checkbox']):not([type='submit']):not([type='button'])"));

            foreach (var input in inputs)
            {
                try
                {
                    var type = input.GetAttribute("type") ?? "text";
                    var name = GetFieldLabel(input);
                    var value = input.GetAttribute("value") ?? "";

                    fields.Add(new ReconField
                    {
                        Type = type,
                        Label = name,
                        IsRequired = input.GetAttribute("required") != null,
                        CurrentValue = value,
                        Options = new List<string>(),
                        Notes = type == "password" ? "Use test credentials" :
                                      type == "email" ? "Use valid email format" :
                                      type == "date" ? "Use valid date format" : ""
                    });
                }
                catch { }
            }

            return fields;
        }

        private List<ReconField> CaptureSelects()
        {
            var fields = new List<ReconField>();
            var selects = _driver.FindElements(By.TagName("select"));

            foreach (var select in selects)
            {
                try
                {
                    var options = select.FindElements(By.TagName("option"))
                        .Select(o => o.Text.Trim())
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .ToList();

                    fields.Add(new ReconField
                    {
                        Type = "select",
                        Label = GetFieldLabel(select),
                        IsRequired = select.GetAttribute("required") != null,
                        Options = options,
                        Notes = $"{options.Count} option(s) available"
                    });
                }
                catch { }
            }

            return fields;
        }

        private List<ReconField> CaptureRadios()
        {
            var groups = new Dictionary<string, ReconField>();
            var radios = _driver.FindElements(By.CssSelector("input[type='radio']"));

            foreach (var radio in radios)
            {
                try
                {
                    var name = radio.GetAttribute("name") ?? "radio";
                    var label = GetRadioLabel(radio);

                    if (!groups.ContainsKey(name))
                    {
                        groups[name] = new ReconField
                        {
                            Type = "radio",
                            Label = name,
                            IsRequired = radio.GetAttribute("required") != null,
                            Options = new List<string>()
                        };
                    }

                    if (!string.IsNullOrWhiteSpace(label))
                        groups[name].Options.Add(label);
                }
                catch { }
            }

            return groups.Values.ToList();
        }

        private List<ReconField> CaptureCheckboxes()
        {
            var fields = new List<ReconField>();
            var checkboxes = _driver.FindElements(By.CssSelector("input[type='checkbox']"));

            foreach (var cb in checkboxes)
            {
                try
                {
                    fields.Add(new ReconField
                    {
                        Type = "checkbox",
                        Label = GetFieldLabel(cb),
                        IsRequired = cb.GetAttribute("required") != null,
                        Options = new List<string> { "checked", "unchecked" },
                        Notes = cb.Selected ? "Currently checked" : "Currently unchecked"
                    });
                }
                catch { }
            }

            return fields;
        }

        private List<ReconField> CaptureTextareas()
        {
            var fields = new List<ReconField>();
            var textareas = _driver.FindElements(By.TagName("textarea"));

            foreach (var ta in textareas)
            {
                try
                {
                    fields.Add(new ReconField
                    {
                        Type = "textarea",
                        Label = GetFieldLabel(ta),
                        IsRequired = ta.GetAttribute("required") != null,
                        Options = new List<string>(),
                        Notes = "Free text input"
                    });
                }
                catch { }
            }

            return fields;
        }

        private List<string> CaptureButtons()
        {
            return _driver.FindElements(By.CssSelector(
                "button, input[type='submit'], input[type='button'], a[role='button']"))
                .Select(b =>
                {
                    try { return b.Text?.Trim() ?? b.GetAttribute("value") ?? ""; }
                    catch { return ""; }
                })
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .ToList();
        }

        private string GetFieldLabel(IWebElement element)
        {
            // Try aria-label first
            var aria = element.GetAttribute("aria-label");
            if (!string.IsNullOrWhiteSpace(aria)) return aria;

            // Try associated <label> via id
            var id = element.GetAttribute("id");
            if (!string.IsNullOrWhiteSpace(id))
            {
                try
                {
                    var label = _driver.FindElement(By.CssSelector($"label[for='{id}']"));
                    if (!string.IsNullOrWhiteSpace(label.Text)) return label.Text.Trim();
                }
                catch { }
            }

            // Try placeholder
            var placeholder = element.GetAttribute("placeholder");
            if (!string.IsNullOrWhiteSpace(placeholder)) return placeholder;

            // Try name attribute
            var name = element.GetAttribute("name");
            if (!string.IsNullOrWhiteSpace(name)) return name;

            return element.GetAttribute("id") ?? "unknown";
        }

        private string GetRadioLabel(IWebElement radio)
        {
            var value = radio.GetAttribute("value");
            if (!string.IsNullOrWhiteSpace(value)) return value;
            return GetFieldLabel(radio);
        }

        private void SaveScreenshot(int stepNumber, string fileNameHint)
        {
            try
            {
                if (_driver is ITakesScreenshot ss)
                {
                    var sanitized = string.Join("_", fileNameHint.Split(Path.GetInvalidFileNameChars()));
                    var fileName = sanitized.Contains("_") ? $"{sanitized}.png" : $"step{stepNumber:D2}_{sanitized}.png";
                    var filePath = Path.Combine(_outputDirectory, fileName);
                    ss.GetScreenshot().SaveAsFile(filePath);
                    Console.WriteLine($"  → Screenshot saved: {fileName}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  ⚠ Screenshot failed: {ex.Message}");
            }
        }

        private void SaveStepMetadata(WizardStepRecon step)
        {
            var sanitized = string.Join("_", step.Title.Split(Path.GetInvalidFileNameChars()));
            var fileName = $"step{step.StepNumber:D2}_{sanitized}.json";
            var filePath = Path.Combine(_outputDirectory, fileName);
            var json = JsonSerializer.Serialize(step, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        private async Task<bool> AdvanceStepAsync(WizardStepRecon step, WizardConfig config)
        {
            await Task.Delay(500);

            var urlBefore = _driver.Url;

            // ── Check explicit navigation actions first ────────────────────────
            foreach (var nav in config.NavigationSteps)
            {
                if (!urlBefore.Contains(nav.Key)) continue;

                Console.WriteLine($"  → Using explicit navigation for: {nav.Key}");

                var actions = nav.Value.Split('|');
                foreach (var action in actions)
                {
                    var selector = action.Trim();
                    try
                    {
                        var el = _driver.FindElement(By.CssSelector(selector));
                        var tagName = el.TagName.ToLower();
                        var type = el.GetAttribute("type")?.ToLower() ?? "";

                        // If it's a text/email/tel input, send random data instead of clicking
                        if (tagName == "input" && type is "text" or "email" or "tel" or "number" or "")
                        {
                            el.Clear();
                            el.SendKeys(GenerateRandomText(el.GetAttribute("id") ?? el.GetAttribute("name") ?? ""));
                        }
                        else
                        {
                            el.Click();
                        }

                        await Task.Delay(800);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"  ⚠ Could not act on '{selector}': {ex.Message}");
                    }
                }

                await Task.Delay(1500);
                if (_driver.Url != urlBefore)
                {
                    Console.WriteLine($"  → Advanced: {urlBefore} → {_driver.Url}");
                    return true;
                }
            }

            // ── Fall back to generic field fill + button detection ─────────────
            FillFieldsWithRandomData(step, config.PaymentCard);
            await Task.Delay(500);

            var nextSelectors = new[]
            {
                "button[type='submit']",
                "input[type='submit']",
                ".btn-next", ".next-btn", ".btn-primary", ".btn-continue"
            };

            var xpathSelectors = new[]
            {
                "//button[contains(translate(text(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'next')]",
                "//button[contains(translate(text(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'continue')]",
                "//button[contains(translate(text(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'proceed')]",
                "//button[contains(translate(text(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'checkout')]",
                "//button[contains(translate(text(),'ABCDEFGHIJKLMNOPQRSTUVWXYZ','abcdefghijklmnopqrstuvwxyz'),'finish')]",
                "//input[@type='submit']"
            };

            foreach (var sel in nextSelectors)
            {
                try
                {
                    var btn = _driver.FindElement(By.CssSelector(sel));
                    if (btn.Displayed && btn.Enabled)
                    {
                        var btnText = btn.Text?.ToLower() ?? "";
                        if (btnText.Contains("back") || btnText.Contains("cancel") || btnText.Contains("remove"))
                            continue;

                        btn.Click();
                        await Task.Delay(2500);

                        if (_driver.Url != urlBefore)
                        {
                            Console.WriteLine($"  → Advanced: {urlBefore} → {_driver.Url}");
                            return true;
                        }
                    }
                }
                catch { }
            }

            foreach (var xpath in xpathSelectors)
            {
                try
                {
                    var btn = _driver.FindElement(By.XPath(xpath));
                    if (btn.Displayed && btn.Enabled)
                    {
                        btn.Click();
                        await Task.Delay(2500);

                        if (_driver.Url != urlBefore)
                        {
                            Console.WriteLine($"  → Advanced via XPath: {urlBefore} → {_driver.Url}");
                            return true;
                        }
                    }
                }
                catch { }
            }

            Console.WriteLine($"  → Could not advance from: {urlBefore}");
            return false;
        }

        private void FillFieldsWithRandomData(WizardStepRecon step, string? paymentCard)
        {
            var random = new Random();

            foreach (var field in step.Fields)
            {
                try
                {
                    IWebElement? el = null;

                    // Try multiple strategies to find the element
                    try { el = _driver.FindElement(By.Name(field.Label)); } catch { }
                    if (el == null) try { el = _driver.FindElement(By.Id(field.Label)); } catch { }
                    if (el == null) try { el = _driver.FindElement(By.CssSelector($"[placeholder='{field.Label}']")); } catch { }
                    if (el == null) try { el = _driver.FindElement(By.CssSelector($"[aria-label='{field.Label}']")); } catch { }
                    if (el == null) continue;

                    switch (field.Type)
                    {
                        case "text":
                            el.Clear();
                            el.SendKeys(GenerateRandomText(field.Label));
                            break;
                        case "email":
                            el.Clear();
                            el.SendKeys($"test{random.Next(1000, 9999)}@example.com");
                            break;
                        case "tel":
                            el.Clear();
                            el.SendKeys($"555{random.Next(1000000, 9999999)}");
                            break;
                        case "date":
                            el.Clear();
                            el.SendKeys(DateTime.Now.AddDays(random.Next(1, 30)).ToString("MM/dd/yyyy"));
                            break;
                        case "number":
                            el.Clear();
                            el.SendKeys(random.Next(1, 100).ToString());
                            break;
                        case "select":
                            if (field.Options.Count > 1)
                            {
                                var opt = field.Options[random.Next(1, field.Options.Count)];
                                var sel = new OpenQA.Selenium.Support.UI.SelectElement(el);
                                sel.SelectByText(opt);
                            }
                            break;
                        case "checkbox":
                            if (!el.Selected) el.Click();
                            break;
                        case "radio":
                            if (field.Options.Any())
                            {
                                var val = field.Options[random.Next(field.Options.Count)];
                                try
                                {
                                    var radio = _driver.FindElement(
                                        By.CssSelector($"input[type='radio'][value='{val}']"));
                                    if (!radio.Selected) radio.Click();
                                }
                                catch { }
                            }
                            break;
                        case "textarea":
                            el.Clear();
                            el.SendKeys("Generated by WizardReconAgent — replace with real test data.");
                            break;
                    }

                    // Handle payment card field specially
                    if ((field.Label.ToLower().Contains("card") ||
                         field.Label.ToLower().Contains("credit") ||
                         field.Label.ToLower().Contains("payment")) &&
                        !string.IsNullOrWhiteSpace(paymentCard))
                    {
                        el.Clear();
                        el.SendKeys(paymentCard);
                    }
                }
                catch { /* skip fields that can't be filled */ }
            }
        }

        private string GenerateRandomText(string fieldLabel)
        {
            var label = fieldLabel.ToLower();
            if (label.Contains("first") || label.Contains("fname")) return "John";
            if (label.Contains("last") || label.Contains("lname")) return "Doe";
            if (label.Contains("name")) return "John Doe";
            if (label.Contains("city")) return "Rochester";
            if (label.Contains("state")) return "NY";
            if (label.Contains("zip") || label.Contains("postal")) return "14604";
            if (label.Contains("address")) return "123 Test Street";
            if (label.Contains("phone") || label.Contains("tel")) return "5555551234";
            return $"TestValue{new Random().Next(100, 999)}";
        }

        private async Task PerformLoginAsync(WizardConfig config)
        {
            _driver.Navigate().GoToUrl(config.BaseUrl);
            await Task.Delay(2000);

            try
            {
                var userField = _driver.FindElement(
                    By.CssSelector("input[type='email'], input[type='text'], input[name='username'], input[name='email']"));
                userField.Clear();
                userField.SendKeys(config.LoginCredentials!.Username);

                var passField = _driver.FindElement(By.CssSelector("input[type='password']"));
                passField.Clear();
                passField.SendKeys(config.LoginCredentials!.Password);

                var loginBtn = _driver.FindElement(
                    By.CssSelector("button[type='submit'], input[type='submit']"));
                loginBtn.Click();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WizardReconAgent] Login failed: {ex.Message}");
            }
        }

        private string GenerateHtmlReport(WizardReconResult result)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html><head><meta charset='UTF-8'>");
            sb.AppendLine("<title>Wizard Recon Report</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body { font-family: -apple-system, sans-serif; margin: 0; background: #f5f5f5; color: #333; }");
            sb.AppendLine(".header { background: #1a1a2e; color: white; padding: 24px 32px; }");
            sb.AppendLine(".header h1 { margin: 0; font-size: 24px; }");
            sb.AppendLine(".header p { margin: 4px 0 0; opacity: 0.7; font-size: 14px; }");
            sb.AppendLine(".step { display: grid; grid-template-columns: 1fr 1fr; gap: 24px; padding: 24px 32px; border-bottom: 1px solid #ddd; background: white; margin-bottom: 16px; }");
            sb.AppendLine(".step-number { background: #1a1a2e; color: white; border-radius: 50%; width: 32px; height: 32px; display: flex; align-items: center; justify-content: center; font-weight: bold; margin-bottom: 12px; }");
            sb.AppendLine(".step-title { font-size: 20px; font-weight: bold; margin-bottom: 4px; }");
            sb.AppendLine(".step-url { font-size: 12px; color: #888; margin-bottom: 16px; }");
            sb.AppendLine(".screenshot img { width: 100%; border: 1px solid #ddd; border-radius: 8px; }");
            sb.AppendLine(".field { background: #f9f9f9; border: 1px solid #e0e0e0; border-radius: 6px; padding: 12px; margin-bottom: 10px; }");
            sb.AppendLine(".field-type { font-size: 11px; font-weight: bold; text-transform: uppercase; color: #888; margin-bottom: 4px; }");
            sb.AppendLine(".field-label { font-size: 15px; font-weight: 600; margin-bottom: 6px; }");
            sb.AppendLine(".field-required { color: #e74c3c; font-size: 11px; margin-left: 6px; }");
            sb.AppendLine(".options { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 6px; }");
            sb.AppendLine(".option { background: #e8f4fd; color: #2980b9; border-radius: 4px; padding: 2px 8px; font-size: 12px; }");
            sb.AppendLine(".notes { font-size: 12px; color: #888; margin-top: 6px; font-style: italic; }");
            sb.AppendLine(".buttons { margin-top: 16px; }");
            sb.AppendLine(".btn-pill { display: inline-block; background: #27ae60; color: white; border-radius: 20px; padding: 4px 14px; font-size: 12px; margin-right: 6px; }");
            sb.AppendLine(".summary { background: #1a1a2e; color: white; padding: 16px 32px; font-size: 13px; opacity: 0.8; }");
            sb.AppendLine("</style></head><body>");

            // Header
            sb.AppendLine("<div class='header'>");
            sb.AppendLine($"<h1>🔍 Wizard Recon Report</h1>");
            sb.AppendLine($"<p>{result.BaseUrl} &nbsp;·&nbsp; {result.Steps.Count} step(s) captured &nbsp;·&nbsp; {result.StartedAt:yyyy-MM-dd HH:mm} UTC</p>");
            sb.AppendLine("</div>");

            // Steps
            foreach (var step in result.Steps)
            {
                var sanitized = string.Join("_", step.Title.Split(Path.GetInvalidFileNameChars()));
                var screenshotFile = $"step{step.StepNumber:D2}_{sanitized}.png";
                var screenshotExists = File.Exists(Path.Combine(_outputDirectory, screenshotFile));

                sb.AppendLine("<div class='step'>");

                // Left: screenshot
                sb.AppendLine("<div class='screenshot'>");
                sb.AppendLine($"<div class='step-number'>{step.StepNumber}</div>");
                sb.AppendLine($"<div class='step-title'>{step.Title}</div>");
                sb.AppendLine($"<div class='step-url'>{step.Url}</div>");
                if (screenshotExists)
                    sb.AppendLine($"<img src='{screenshotFile}' alt='Step {step.StepNumber} screenshot' />");
                else
                    sb.AppendLine("<p style='color:#888'>No screenshot available</p>");
                sb.AppendLine("</div>");

                // Right: metadata
                sb.AppendLine("<div class='metadata'>");
                sb.AppendLine($"<h3 style='margin-top:0'>{step.Fields.Count} Field(s) Discovered</h3>");

                foreach (var field in step.Fields)
                {
                    sb.AppendLine("<div class='field'>");
                    sb.AppendLine($"<div class='field-type'>{field.Type}</div>");
                    sb.AppendLine($"<div class='field-label'>{field.Label}{(field.IsRequired ? "<span class='field-required'>* required</span>" : "")}</div>");

                    if (field.Options.Any())
                    {
                        sb.AppendLine("<div class='options'>");
                        foreach (var opt in field.Options)
                            sb.AppendLine($"<span class='option'>{opt}</span>");
                        sb.AppendLine("</div>");
                    }

                    if (!string.IsNullOrWhiteSpace(field.Notes))
                        sb.AppendLine($"<div class='notes'>{field.Notes}</div>");

                    sb.AppendLine("</div>");
                }

                if (step.Buttons.Any())
                {
                    sb.AppendLine("<div class='buttons'><strong>Buttons:</strong><br/><br/>");
                    foreach (var btn in step.Buttons)
                        sb.AppendLine($"<span class='btn-pill'>{btn}</span>");
                    sb.AppendLine("</div>");
                }

                sb.AppendLine("</div>"); // metadata
                sb.AppendLine("</div>"); // step
            }

            // Summary
            sb.AppendLine("<div class='summary'>");
            sb.AppendLine($"Generated by WizardReconAgent &nbsp;·&nbsp; SeleniumTestProject &nbsp;·&nbsp; {result.CompletedAt:yyyy-MM-dd HH:mm} UTC");
            sb.AppendLine("</div>");
            sb.AppendLine("</body></html>");

            var reportPath = Path.Combine(_outputDirectory, "wizard_summary.html");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            return reportPath;
        }
    }

    // ── Model classes ─────────────────────────────────────────────────────────

    public class WizardConfig
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string WizardStartUrl { get; set; } = string.Empty;
        public LoginCredentials? LoginCredentials { get; set; }
        public bool UseRandomData { get; set; } = true;
        public string? PaymentCard { get; set; }
        public int MaxSteps { get; set; } = 20;

        /// <summary>
        /// Optional explicit navigation steps per page.
        /// Key = partial URL match or page title match.
        /// Value = CSS selector of the element to click to advance.
        /// Use this when the generic Next/Submit button detection doesn't work
        /// e.g. for inventory pages, product listings, or custom navigation flows.
        /// </summary>
        public Dictionary<string, string> NavigationSteps { get; set; } = new();
    }

    public class LoginCredentials
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class WizardReconResult
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string ReconDirectory { get; set; } = string.Empty;
        public string HtmlReportPath { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime CompletedAt { get; set; }
        public List<WizardStepRecon> Steps { get; set; } = new();
    }

    public class WizardStepRecon
    {
        public int StepNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public List<ReconField> Fields { get; set; } = new();
        public List<string> Buttons { get; set; } = new();
    }

    public class ReconField
    {
        public string Type { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
        public string CurrentValue { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
        public string Notes { get; set; } = string.Empty;
    }
}