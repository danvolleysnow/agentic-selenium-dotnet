using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using SeleniumTestProject.Agentic;
using SeleniumTestProject.TestCaseGeneration;
using Microsoft.SemanticKernel;

namespace SeleniumTestProject.Tests
{
    [TestFixture]
    public class WikipediaResearchTestsTest
    {
        private IWebDriver driver = null!;
        private AgenticExecutor agenticExecutor = null!;
        private LoginPage.LoginPage loginPage = null!;
        private Kernel _kernel = null!;
        private ZephyrTestCaseGenerator _zephyrGenerator = null!;
        private ZephyrExporter _zephyrExporter = null!;

        [SetUp]
        public void Setup()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1920,1080");
            driver = new ChromeDriver(options);
            driver.Manage().Window.Maximize();

            string mockToken = "mock-token-for-demo";
            agenticExecutor = new AgenticExecutor(driver, mockToken);
            loginPage = new LoginPage.LoginPage(driver);

            // Build Semantic Kernel with OpenAI.
            // Set OPENAI_API_KEY in your local environment — never check API keys into source control.
            // Set OPENAI_MODEL to override the model (default: gpt-4o-mini)
            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";

            _kernel = !string.IsNullOrWhiteSpace(apiKey)
                ? Kernel.CreateBuilder()
                    .AddOpenAIChatCompletion(model, apiKey)
                    .Build()
                : null!;

            _zephyrGenerator = _kernel != null ? new ZephyrTestCaseGenerator(_kernel) : null!;
            _zephyrExporter = new ZephyrExporter(outputDirectory: "ZephyrExports");
        }

        [TearDown]
        public void TearDown()
        {
            driver?.Quit();
        }

        [Test, Category("Integration"), Explicit("Integration test that performs live web interactions")]
        public async Task ExploreTestAutomationHistory()
        {
            driver.Navigate().GoToUrl("https://en.wikipedia.org");

            var goal = new TestGoal
            {
                Scenario = "Research the history of test automation",
                Objectives = new[]
                {
                    "Search for 'Test Automation' article",
                    "Extract key historical information",
                    "Identify major testing frameworks mentioned"
                },
                Context = new Dictionary<string, object>
                {
                    ["BaseUrl"] = "https://en.wikipedia.org",
                    ["Topic"] = "Test Automation"
                }
            };

            var result = await agenticExecutor.ExecuteGoal(goal, driver);

            Console.WriteLine("\n=== RESEARCH COMPLETE ===");
            foreach (var step in result.ExecutedSteps)
                Console.WriteLine($"✓ {step}");

            Assert.That(result.Success, Is.True, result.FailureReason ?? "Test goal execution failed");
        }

        /// <summary>
        /// Runs the Wikipedia test automation research goal, then uses the AI agent
        /// to generate Zephyr test cases from the same goal and exports them to CSV.
        /// </summary>
        [Test, Category("Integration"), Explicit("Integration test that performs live web interactions")]
        public async Task ExploreTestAutomationHistory_AndExportToZephyr()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            driver.Navigate().GoToUrl("https://en.wikipedia.org");

            var scenario = "Research the history of test automation";
            var objectives = new[]
            {
                "Search for 'Test Automation' article",
                "Extract key historical information",
                "Identify major testing frameworks mentioned"
            };
            var context = new Dictionary<string, object>
            {
                ["BaseUrl"] = "https://en.wikipedia.org",
                ["Topic"] = "Test Automation"
            };

            // ── 1. Execute the agentic goal ───────────────────────────────────────
            var goal = new TestGoal
            {
                Scenario = scenario,
                Objectives = objectives,
                Context = context
            };

            var result = await agenticExecutor.ExecuteGoal(goal, driver);

            Console.WriteLine("\n=== RESEARCH COMPLETE ===");
            foreach (var step in result.ExecutedSteps)
                Console.WriteLine($"✓ {step}");

            Assert.That(result.Success, Is.True, result.FailureReason ?? "Test goal execution failed");

            // ── 2. Generate Zephyr test cases from the same goal ─────────────────
            Console.WriteLine("\n=== GENERATING ZEPHYR TEST CASES ===");
            var testCases = await _zephyrGenerator.GenerateAsync(
                scenario: scenario,
                objectives: string.Join(", ", objectives),
                context: "Wikipedia, no authentication required, desktop browser",
                folderPath: "/Wikipedia/Test Automation"
            );

            Assert.That(testCases, Is.Not.Empty, "Agent should generate at least one test case");
            foreach (var tc in testCases)
                Console.WriteLine($"  • [{tc.Priority}] {tc.Name} — {tc.TestSteps.Count} step(s)");

            // ── 3. Export to Zephyr CSV ───────────────────────────────────────────
            Console.WriteLine("\n=== EXPORTING TO ZEPHYR CSV ===");
            var exportPath = _zephyrExporter.Export(testCases, filePrefix: "Wikipedia_TestAutomation");

            Assert.That(File.Exists(exportPath), Is.True, "CSV export file should exist");
            Console.WriteLine($"Zephyr import file ready: {exportPath}");
        }

        [Test, Category("Integration"), Explicit("Integration test that performs live web interactions")]
        public async Task ExploreProgrammingLanguage()
        {
            driver.Navigate().GoToUrl("https://en.wikipedia.org");

            var goal = new TestGoal
            {
                Scenario = "Learn about C# programming language",
                Objectives = new[]
                {
                    "Search for 'C Sharp programming language' article",
                    "Extract key information about the language",
                    "Identify related frameworks mentioned"
                },
                Context = new Dictionary<string, object>
                {
                    ["BaseUrl"] = "https://en.wikipedia.org",
                    ["Topic"] = "C#"
                }
            };

            var result = await agenticExecutor.ExecuteGoal(goal, driver);

            Console.WriteLine("\n=== RESEARCH COMPLETE ===");
            foreach (var step in result.ExecutedSteps)
                Console.WriteLine($"✓ {step}");

            Assert.That(result.Success, Is.True, result.FailureReason ?? "Test goal execution failed");
        }

        [Test, Category("Integration"), Explicit("Integration test that performs live web interactions")]
        public async Task ExploreSnowboarding()
        {
            driver.Navigate().GoToUrl("https://en.wikipedia.org");

            var goal = new TestGoal
            {
                Scenario = "Learn about snowboarding",
                Objectives = new[]
                {
                    "Search for 'Snowboarding' article",
                    "Extract key information about the sport",
                    "Identify related sports mentioned"
                },
                Context = new Dictionary<string, object>
                {
                    ["BaseUrl"] = "https://en.wikipedia.org",
                    ["Topic"] = "Snowboarding"
                }
            };

            var result = await agenticExecutor.ExecuteGoal(goal, driver);

            Console.WriteLine("\n=== RESEARCH COMPLETE ===");
            foreach (var step in result.ExecutedSteps)
                Console.WriteLine($"✓ {step}");

            Assert.That(result.Success, Is.True, result.FailureReason ?? "Test goal execution failed");
        }

        [Test]
        public async Task ExploreHackerNewsTopStories()
        {
            driver.Navigate().GoToUrl("https://news.ycombinator.com");

            var goal = new TestGoal
            {
                Scenario = "Research trending tech topics on HackerNews",
                Objectives = new[]
                {
                    "Find top story titles",
                    "Extract story scores",
                    "Identify story authors",
                    "Log findings to JSON"
                },
                Context = new Dictionary<string, object>
                {
                    ["Site"] = "HackerNews",
                    ["MaxStories"] = 5
                }
            };

            var result = await agenticExecutor.ExecuteGoal(goal, driver);

            Console.WriteLine("\n=== RESEARCH COMPLETE ===");
            foreach (var step in result.ExecutedSteps)
                Console.WriteLine($"✓ {step}");

            Assert.That(result.Success, Is.True, result.FailureReason);
        }
    }
}
