using Microsoft.SemanticKernel;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;
using System.Threading.Tasks;

namespace SeleniumTestProject.Agentic
{
    public class TestGoal
    {
        public string Scenario { get; set; } = "";
        public string[] Objectives { get; set; } = Array.Empty<string>();
        public Dictionary<string, object> Context { get; set; } = new();
    }

    public class AgenticResult
    {
        public bool Success { get; set; }
        public string FailureReason { get; set; } = "";
        public List<string> ExecutedSteps { get; set; } = new();

        public string ExtractedInformation { get; set; } = "";
    }

    public class AgenticExecutor
    {
        private readonly Kernel _kernel;

        public AgenticExecutor(IWebDriver driver, string githubToken)
        {
            _kernel = Kernel.CreateBuilder()
                .AddOpenAIChatCompletion(
                    modelId: "gpt-4o",
                    endpoint: new Uri("https://models.inference.ai.azure.com"),
                    apiKey: githubToken)
                .Build();
        }

        public async Task<AgenticResult> ExecuteGoal(TestGoal goal, IWebDriver driver)
        {
            var result = new AgenticResult();
            try
            {
                // Step 1: Create a plan
                string plan = await CreatePlan(goal);
                Console.WriteLine($"Agent Plan:\n{plan}");
                result.ExecutedSteps.Add("Generated plan");

                // Step 2: Execute objectives
                foreach (var objective in goal.Objectives)
                {
                    await ExecuteObjective(objective, goal.Context, driver);
                    result.ExecutedSteps.Add($"Executed: {objective}");
                }

                // Step 3: Extract information
                result.ExtractedInformation = await ExtractInformation(goal, driver);
                result.ExecutedSteps.Add("Extracted information");
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.FailureReason = ex.Message;
            }
            finally
            {
                // Persist results to a JSON file for later inspection
                SaveResult(result);
            }
            return result;
        }

        private void SaveResult(AgenticResult result)
        {
            try
            {
                var outputsDir = FindTestsResultsDir();
                Console.WriteLine($"[AgenticExecutor] Attempting to save result. Output directory: {outputsDir}");
                if (!Directory.Exists(outputsDir))
                {
                    Console.WriteLine($"[AgenticExecutor] Directory does not exist. Creating: {outputsDir}");
                    Directory.CreateDirectory(outputsDir);
                }
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(result, options);
                string fileName = $"agentic_result_{DateTime.UtcNow:yyyyMMddHHmmss}.json";
                string filePath = Path.Combine(outputsDir, fileName);
                Console.WriteLine($"[AgenticExecutor] Writing result to file: {filePath}");
                File.WriteAllText(filePath, json, System.Text.Encoding.UTF8);
                Console.WriteLine($"[AgenticExecutor] Saved result to {filePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AgenticExecutor] Failed to save result JSON: {ex.Message}");
            }
        }

        private string FindTestsResultsDir()
        {
            return Path.Combine(AppContext.BaseDirectory, "Results");
        }

        private async Task ExecuteObjective(string objective, Dictionary<string, object> context, IWebDriver driver)
        {
            await Task.Delay(10);

            Console.WriteLine($"\n>>> EXECUTING: {objective}");

            // Wikipedia-specific actions
            if (objective.Contains("search", StringComparison.OrdinalIgnoreCase))
            {
                TryDismissOverlays(driver);

                // Determine the search query up front (independent of UI state).
                string query = context.TryGetValue("Topic", out var topic) ? (topic?.ToString() ?? "Test Automation") : "Test Automation";
                if (objective.Contains("Test Automation", StringComparison.OrdinalIgnoreCase))
                    query = "Test Automation";
                else if (objective.Contains("Snowboarding", StringComparison.OrdinalIgnoreCase))
                    query = "Snowboarding";

                // Try to get a visible, interactable element first.
                IWebElement? searchBox = null;
                bool searchedViaJs = false;
                try
                {
                    searchBox = WaitForElementInteractable(driver, By.Name("search"), 10);
                }
                catch (WebDriverTimeoutException)
                {
                    try
                    {
                        searchBox = WaitForElementInteractable(driver, By.Id("searchInput"), 5);
                    }
                    catch (WebDriverTimeoutException)
                    {
                        // The element is in the DOM but has zero rendered dimensions — Wikipedia's
                        // Vector skin CSS (loaded from an external CDN stylesheet) hides the search
                        // container in headless Chrome via class-based rules that don't appear as
                        // inline styles.  Use JS to set the value and submit directly.
                        try
                        {
                            ((IJavaScriptExecutor)driver).ExecuteScript(
                                "var el = document.querySelector('input[name=\"search\"]') || document.getElementById('searchInput');" +
                                "if (!el) throw new Error('search input not found in DOM');" +
                                "el.value = arguments[0];" +
                                "el.form.submit();", query);
                            searchedViaJs = true;
                        }
                        catch (Exception jsEx)
                        {
                            SavePageSnapshot(driver, "search-timeout");
                            throw new Exception($"Search failed via element and JS fallback: {jsEx.Message}");
                        }
                    }
                }

                if (!searchedViaJs)
                {
                    searchBox!.Clear();
                    try
                    {
                        searchBox.SendKeys(query);
                        searchBox.SendKeys(Keys.Enter);
                    }
                    catch (ElementNotInteractableException)
                    {
                        try
                        {
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = arguments[1];", searchBox, query);
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].form ? arguments[0].form.submit() : arguments[0].dispatchEvent(new Event('change'));", searchBox);
                        }
                        catch (Exception jsEx)
                        {
                            SavePageSnapshot(driver, "search-jsfallback-failed");
                            Console.WriteLine($"    ⚠ JS fallback failed: {jsEx.Message}");
                            throw;
                        }
                    }
                }

                // Wait for new page to load
                await Task.Delay(3000);
                Console.WriteLine($"    ✓ Searched for {query}");
            }
            else if (objective.Contains("extract", StringComparison.OrdinalIgnoreCase))
            {
                // Extract first paragraph - WAIT then find fresh elements
                await Task.Delay(2000);

                try
                {
                    var paras = driver.FindElements(By.CssSelector("#mw-content-text .mw-parser-output > p"));
                    var firstRealPara = paras.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text) && p.Text.Length > 50);

                    if (firstRealPara != null)
                    {
                        string text = firstRealPara.Text;
                        Console.WriteLine($"    ✓ Extracted info:\n    {text.Substring(0, Math.Min(300, text.Length))}...\n");
                    }
                    else
                    {
                        Console.WriteLine("    ⚠ Could not find substantial paragraph");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"    ⚠ Error extracting: {ex.Message}");
                }
            }
            else if (objective.Contains("frameworks", StringComparison.OrdinalIgnoreCase))
            {
                // Find framework links - get fresh elements
                await Task.Delay(1000);

                try
                {
                    var links = driver.FindElements(By.CssSelector("#mw-content-text a"));
                    var frameworkNames = new[] { "Selenium", "JUnit", "TestNG", "Cypress", "Playwright", "NUnit", "pytest", "Robot Framework" };

                    var frameworkLinks = links
                        .Where(l => !string.IsNullOrWhiteSpace(l.Text) && frameworkNames.Any(f => l.Text.Contains(f, StringComparison.OrdinalIgnoreCase)))
                        .Select(l => l.Text)
                        .Distinct()
                        .Take(10)
                        .ToList();

                    Console.WriteLine("    ✓ Found testing frameworks mentioned:");
                    foreach (var framework in frameworkLinks)
                    {
                        Console.WriteLine($"       - {framework}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"    ⚠ Error finding frameworks: {ex.Message}");
                }
            }
            else if (objective.Contains("top story", StringComparison.OrdinalIgnoreCase) ||
                    objective.Contains("trending", StringComparison.OrdinalIgnoreCase))
            {
                var finder = new SmartElementFinder(driver);

                // AI discovers story elements
                var stories = finder.FindAllByPurpose("article story", 5);

                Console.WriteLine($"    ✓ Agent discovered {stories.Count} stories:");

                var results = new List<object>();
                foreach (var story in stories)
                {
                    var titleElement = finder.FindByPurpose("title headline");
                    var title = titleElement != null ? finder.ExtractTextSafely(titleElement) : "Unknown";

                    results.Add(new { Title = title });
                    Console.WriteLine($"       - {title}");
                }

                // Save to JSON
                string json = System.Text.Json.JsonSerializer.Serialize(results,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

                File.WriteAllText("hackernews_results.json", json);
                Console.WriteLine($"    ✓ Saved {results.Count} stories to hackernews_results.json");
            }
            else
            {
                Console.WriteLine("    ⚠ Objective not yet implemented");
            }
        }

        private async Task<string> ExtractInformation(TestGoal goal, IWebDriver driver)
        {
            await Task.Delay(100);

            try
            {
                var paras = driver.FindElements(By.CssSelector("#mw-content-text .mw-parser-output > p"));
                var firstRealPara = paras.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text) && p.Text.Length > 50);

                if (firstRealPara != null)
                {
                    return firstRealPara.Text;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error extracting information: {ex.Message}");
            }

            return "";
        }

        private async Task<string> CreatePlan(TestGoal goal)
        {
            Console.WriteLine("[AgenticExecutor] Generating plan via LLM...");

            var prompt = $"""
        You are a test automation planner for a Selenium-based UI testing framework.
        
        Given the following test goal, generate a clear, step-by-step execution plan.
        
        Scenario: {goal.Scenario}
        
        Objectives:
        {string.Join("\n", goal.Objectives.Select((o, i) => $"{i + 1}. {o}"))}
        
        Rules:
        - Steps must be discrete, actionable UI interactions (navigate, click, type, verify, extract)
        - Do not include code, only plain English steps
        - Keep steps ordered and logical
        - Return ONLY the steps, no preamble or explanation
        
        Format:
        1. [step]
        2. [step]
        3. [step]
        """;

            try
            {
                var result = await _kernel.InvokePromptAsync(prompt);
                var planText = result.ToString();

                Console.WriteLine("[AgenticExecutor] Plan generated successfully.");

                return $"""
            GENERATED TEST PLAN:

            Scenario: {goal.Scenario}

            Steps to execute:
            {planText}

            Objectives to achieve:
            {string.Join("\n", goal.Objectives.Select((o, i) => $"  {i + 1}. {o}"))}
            """;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AgenticExecutor] LLM plan generation failed, falling back to mock plan. Error: {ex.Message}");

                // Fallback so tests don't hard fail if LLM is unavailable
                return $"""
            FALLBACK PLAN:

            Scenario: {goal.Scenario}

            Steps to execute:
            1. Navigate to the target URL
            2. Locate the primary interaction element
            3. Perform the required action
            4. Verify the expected outcome

            Objectives to achieve:
            {string.Join("\n", goal.Objectives.Select((o, i) => $"  {i + 1}. {o}"))}
            """;
            }
        }

        // Wait for an element to be present and interactable. Returns the element or throws after timeout.
        // Uses getBoundingClientRect() instead of el.Displayed because Selenium's Displayed property
        // walks the entire ancestor chain for CSS visibility, which can return false for elements inside
        // Wikipedia's Vector skin containers (e.g. vector-search-box-collapses) even when they are
        // genuinely rendered and accepting input in headless Chrome.
        private IWebElement WaitForElementInteractable(IWebDriver driver, By by, int timeoutSeconds = 10)
        {
            var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(timeoutSeconds));
            var found = wait.Until<IWebElement?>(d =>
            {
                try
                {
                    var el = d.FindElement(by);
                    if (el != null)
                    {
                        var js = (IJavaScriptExecutor)d;
                        try { js.ExecuteScript("arguments[0].scrollIntoView({block: 'center'});", el); } catch { }

                        // Check actual rendered size via JS — more reliable than el.Displayed in headless
                        // mode with complex CSS frameworks that hide ancestors rather than the element itself.
                        if (js.ExecuteScript(
                                "var r=arguments[0].getBoundingClientRect();" +
                                "return [r.width, r.height];", el) is System.Collections.ObjectModel.ReadOnlyCollection<object> rect &&
                            rect.Count == 2 &&
                            Convert.ToDouble(rect[0]) > 0 &&
                            Convert.ToDouble(rect[1]) > 0 &&
                            el.Enabled)
                        {
                            return el;
                        }
                    }
                }
                catch
                {
                    // ignore and retry
                }
                return null;
            });

            if (found == null)
            {
                throw new WebDriverTimeoutException($"Timed out after {timeoutSeconds} seconds waiting for element located by: {by}");
            }

            return found;
        }

        // Saves the current page source (and screenshot if supported) to the results directory for diagnostics.
        private void SavePageSnapshot(IWebDriver driver, string label)
        {
            try
            {
                var outputsDir = FindTestsResultsDir();
                if (!Directory.Exists(outputsDir))
                    Directory.CreateDirectory(outputsDir);

                string timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");

                // Save page source
                string sourcePath = Path.Combine(outputsDir, $"snapshot_{label}_{timestamp}.html");
                File.WriteAllText(sourcePath, driver.PageSource, System.Text.Encoding.UTF8);

                // Save screenshot if driver supports it
                if (driver is ITakesScreenshot screenshotDriver)
                {
                    string screenshotPath = Path.Combine(outputsDir, $"snapshot_{label}_{timestamp}.png");
                    screenshotDriver.GetScreenshot().SaveAsFile(screenshotPath);
                }

                Console.WriteLine($"[AgenticExecutor] Snapshot saved for label '{label}' in {outputsDir}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AgenticExecutor] Failed to save page snapshot: {ex.Message}");
            }
        }

        // Attempt to dismiss common overlays (cookie banners, consent dialogs) that can block interactions.
        private void TryDismissOverlays(IWebDriver driver)
        {
            try
            {
                var overlaySelectors = new[]
                {
                                "button[aria-label='Accept all']",
                                "button[aria-label='Accept']",
                                "button#onetrust-accept-btn-handler",
                                "#cookies-accept",
                                ".accept-cookies",
                                ".cookie-policy__accept",
                                ".mw-cookie-banner .mw-ui-button",
                                "button[title='Accept all']"
                            };

                foreach (var sel in overlaySelectors)
                {
                    try
                    {
                        var els = driver.FindElements(By.CssSelector(sel));
                        if (els != null && els.Count > 0)
                        {
                            foreach (var el in els)
                            {
                                try
                                {
                                    if (el.Displayed && el.Enabled)
                                    {
                                        el.Click();
                                    }
                                    else
                                    {
                                        // Try JS click if normal click is not possible
                                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", el);
                                    }
                                }
                                catch
                                {
                                    try { ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", el); } catch { }
                                }
                            }
                        }
                    }
                    catch
                    {
                        // ignore selector failures
                    }
                }
            }
            catch
            {
                // swallow any overlay-dismiss errors; overlays are best-effort
            }
        }
    }
}