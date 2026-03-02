using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenQA.Selenium;

namespace SeleniumTestProject.Agentic
{
    /// <summary>
    /// WizardExecutor runs a targeted multi-step wizard workflow using the TestGoal pattern.
    /// 
    /// Each wizard step is defined as a TestGoal — the AgenticExecutor reasons about the
    /// objective for that step, fills in the fields, and advances to the next page.
    /// The result of each step is passed forward as context for the next step.
    ///
    /// Use WizardReconAgent first to map the wizard, then use WizardExecutor to run
    /// targeted test scenarios with specific values.
    /// </summary>
    public class WizardExecutor
    {
        private readonly AgenticExecutor _agenticExecutor;
        private readonly IWebDriver _driver;

        public WizardExecutor(AgenticExecutor agenticExecutor, IWebDriver driver)
        {
            _agenticExecutor = agenticExecutor;
            _driver          = driver;
        }

        /// <summary>
        /// Executes a full wizard run defined as an ordered list of WizardStep goals.
        /// Steps are executed in sequence — each step's result is passed as context to the next.
        /// </summary>
        public async Task<WizardExecutionResult> RunAsync(WizardRun wizardRun)
        {
            Console.WriteLine($"\n[WizardExecutor] Starting wizard run: {wizardRun.Name}");

            var executionResult = new WizardExecutionResult
            {
                WizardName = wizardRun.Name,
                StartedAt  = DateTime.UtcNow
            };

            // ── Login if credentials provided ─────────────────────────────────
            if (wizardRun.LoginCredentials != null)
            {
                Console.WriteLine("[WizardExecutor] Logging in...");
                await PerformLoginAsync(wizardRun);
                await Task.Delay(2000);
            }

            // ── Navigate to wizard start ──────────────────────────────────────
            if (!string.IsNullOrWhiteSpace(wizardRun.WizardStartUrl))
                _driver.Navigate().GoToUrl(wizardRun.WizardStartUrl);

            await Task.Delay(2000);

            // ── Execute each step in sequence ─────────────────────────────────
            AgenticResult? previousResult = null;

            foreach (var step in wizardRun.Steps)
            {
                Console.WriteLine($"\n[WizardExecutor] Step {step.StepNumber}: {step.Goal.Scenario}");

                // Pass forward context from the previous step
                if (previousResult != null)
                {
                    step.Goal.Context["PreviousStepResult"]      = previousResult.ExtractedInformation;
                    step.Goal.Context["PreviousStepSuccess"]     = previousResult.Success;
                    step.Goal.Context["PreviousStepExecutedSteps"] = string.Join(", ", previousResult.ExecutedSteps);
                }

                var stepResult = await _agenticExecutor.ExecuteGoal(step.Goal, _driver);

                var stepExecution = new WizardStepExecution
                {
                    StepNumber    = step.StepNumber,
                    StepName      = step.Goal.Scenario,
                    Success       = stepResult.Success,
                    FailureReason = stepResult.FailureReason,
                    ExecutedSteps = stepResult.ExecutedSteps
                };

                executionResult.StepResults.Add(stepExecution);

                Console.WriteLine(stepResult.Success
                    ? $"  ✓ Step {step.StepNumber} passed"
                    : $"  ✗ Step {step.StepNumber} failed: {stepResult.FailureReason}");

                // Stop if a step fails and StopOnFailure is set
                if (!stepResult.Success && wizardRun.StopOnFailure)
                {
                    Console.WriteLine($"[WizardExecutor] Stopping — step {step.StepNumber} failed.");
                    break;
                }

                previousResult = stepResult;
                await Task.Delay(1500);
            }

            executionResult.CompletedAt = DateTime.UtcNow;
            executionResult.Success     = executionResult.StepResults.TrueForAll(s => s.Success);

            Console.WriteLine($"\n[WizardExecutor] Run complete — " +
                $"{executionResult.StepResults.FindAll(s => s.Success).Count}/{wizardRun.Steps.Count} step(s) passed.");

            return executionResult;
        }

        private async Task PerformLoginAsync(WizardRun wizardRun)
        {
            _driver.Navigate().GoToUrl(wizardRun.BaseUrl);
            await Task.Delay(2000);

            try
            {
                var userField = _driver.FindElement(
                    By.CssSelector("input[type='email'], input[type='text'], input[name='username'], input[name='email']"));
                userField.Clear();
                userField.SendKeys(wizardRun.LoginCredentials!.Username);

                var passField = _driver.FindElement(By.CssSelector("input[type='password']"));
                passField.Clear();
                passField.SendKeys(wizardRun.LoginCredentials!.Password);

                var loginBtn = _driver.FindElement(
                    By.CssSelector("button[type='submit'], input[type='submit']"));
                loginBtn.Click();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WizardExecutor] Login failed: {ex.Message}");
            }
        }
    }

    // ── Configuration models ──────────────────────────────────────────────────

    /// <summary>
    /// Defines a complete wizard run — login, start URL, and an ordered list of steps.
    /// Build this from the output of WizardReconAgent to create targeted test scenarios.
    /// </summary>
    public class WizardRun
    {
        public string Name             { get; set; } = string.Empty;
        public string BaseUrl          { get; set; } = string.Empty;
        public string WizardStartUrl   { get; set; } = string.Empty;
        public LoginCredentials? LoginCredentials { get; set; }
        public bool StopOnFailure      { get; set; } = true;
        public List<WizardStep> Steps  { get; set; } = new();
    }

    /// <summary>
    /// A single step in a wizard run — maps directly to a TestGoal.
    /// </summary>
    public class WizardStep
    {
        public int StepNumber  { get; set; }
        public TestGoal Goal   { get; set; } = new();
    }

    // ── Result models ─────────────────────────────────────────────────────────

    public class WizardExecutionResult
    {
        public string WizardName                    { get; set; } = string.Empty;
        public bool Success                         { get; set; }
        public DateTime StartedAt                   { get; set; }
        public DateTime CompletedAt                 { get; set; }
        public List<WizardStepExecution> StepResults { get; set; } = new();
    }

    public class WizardStepExecution
    {
        public int StepNumber          { get; set; }
        public string StepName         { get; set; } = string.Empty;
        public bool Success            { get; set; }
        public string FailureReason    { get; set; } = string.Empty;
        public List<string> ExecutedSteps { get; set; } = new();
    }
}
