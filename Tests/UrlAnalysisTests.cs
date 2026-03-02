using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Microsoft.SemanticKernel;
using SeleniumTestProject.TestCaseGeneration;

namespace SeleniumTestProject.Tests
{
    /// <summary>
    /// Demonstrates AI-powered test case generation from live URL analysis.
    ///
    /// The agent navigates to a URL using Selenium, analyses the page structure
    /// (forms, inputs, buttons, navigation, sections), then uses the AI to suggest
    /// test cases and generate scaffolded TestGoal stubs — no user story required.
    ///
    /// Output location: bin/Debug/net10.0/GeneratedTests/
    /// </summary>
    [TestFixture]
    public class UrlAnalysisTests
    {
        private IWebDriver _driver = null!;
        private Kernel _kernel = null!;
        private TestScaffoldGenerator _scaffoldGenerator = null!;

        [SetUp]
        public void Setup()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1920,1080");
            _driver = new ChromeDriver(options);
            _driver.Manage().Window.Maximize();

            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            var model  = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";

            _kernel = !string.IsNullOrWhiteSpace(apiKey)
                ? Kernel.CreateBuilder()
                    .AddOpenAIChatCompletion(model, apiKey)
                    .Build()
                : null!;

            _scaffoldGenerator = _kernel != null
                ? new TestScaffoldGenerator(_kernel, outputDirectory: "GeneratedTests")
                : null!;
        }

        [TearDown]
        public void TearDown()
        {
            _driver?.Quit();
        }

        /// <summary>
        /// Analyses the SauceDemo login page and generates suggested test cases
        /// and TestGoal stubs. A good first demo — well-known test site with
        /// a login form, inputs, and buttons that the agent can reason about.
        /// </summary>
        [Test]
        public async Task GenerateTestsFromUrl_SauceDemoLogin()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            var url    = "https://www.saucedemo.com";
            var result = await _scaffoldGenerator.GenerateFromUrlAsync(url, _driver);

            PrintResults(result);

            Assert.That(result.TestCases,              Is.Not.Empty, "Should generate at least one test case");
            Assert.That(File.Exists(result.ZephyrCsvPath),  Is.True, "Zephyr CSV should exist");
            Assert.That(File.Exists(result.NUnitStubPath),  Is.True, "NUnit stub file should exist");
        }

        /// <summary>
        /// Analyses Wikipedia's homepage and generates suggested test cases
        /// based on the search functionality, navigation, and page structure.
        /// </summary>
        [Test]
        [Category("Integration")]
        [Explicit("Integration test that performs live web interactions")]
        public async Task GenerateTestsFromUrl_Wikipedia()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            var url    = "https://en.wikipedia.org";
            var result = await _scaffoldGenerator.GenerateFromUrlAsync(url, _driver);

            PrintResults(result);

            Assert.That(result.TestCases,              Is.Not.Empty, "Should generate at least one test case");
            Assert.That(File.Exists(result.ZephyrCsvPath),  Is.True, "Zephyr CSV should exist");
            Assert.That(File.Exists(result.NUnitStubPath),  Is.True, "NUnit stub file should exist");
        }

        /// <summary>
        /// Analyse any URL — update the url variable and run to generate
        /// suggested test cases and TestGoal stubs for your own application.
        /// </summary>
        [Test]
        [Category("Integration")]
        [Explicit("Update the url variable to point at your application before running")]
        public async Task GenerateTestsFromUrl_Custom()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            // ── Point this at any URL ─────────────────────────────────────────────
            var url = "https://your-app.com";
            // ─────────────────────────────────────────────────────────────────────

            var result = await _scaffoldGenerator.GenerateFromUrlAsync(url, _driver);

            PrintResults(result);

            Assert.That(result.TestCases,              Is.Not.Empty, "Should generate at least one test case");
            Assert.That(File.Exists(result.ZephyrCsvPath),  Is.True, "Zephyr CSV should exist");
            Assert.That(File.Exists(result.NUnitStubPath),  Is.True, "NUnit stub file should exist");
        }

        private void PrintResults(ScaffoldResult result)
        {
            Console.WriteLine($"\n=== PAGE ANALYSIS COMPLETE ===");
            Console.WriteLine($"Generated {result.TestCases.Count} test case(s):");
            foreach (var tc in result.TestCases)
                Console.WriteLine($"  • [{tc.Priority}] {tc.Name}");

            Console.WriteLine($"\nZephyr CSV : {result.ZephyrCsvPath}");
            Console.WriteLine($"NUnit Stubs: {result.NUnitStubPath}");
        }
    }
}
