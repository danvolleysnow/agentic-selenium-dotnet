using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Microsoft.SemanticKernel;
using SeleniumTestProject.TestCaseGeneration;

namespace SeleniumTestProject.Tests
{
    /// <summary>
    /// Demonstrates AI-powered test case generation from Jira user stories.
    ///
    /// Two workflows are supported:
    ///   1. Manual  — paste a user story directly into the test
    ///   2. Jira API — provide a Jira issue key and the story is fetched automatically
    ///
    /// Both workflows produce:
    ///   - A Zephyr Scale CSV import file
    ///   - Scaffolded TestGoal stubs ready to implement
    ///
    /// Output location: bin/Debug/net10.0/GeneratedTests/
    /// </summary>
    [TestFixture]
    public class JiraStoryTests
    {
        private Kernel _kernel = null!;
        private TestScaffoldGenerator _scaffoldGenerator = null!;

        [SetUp]
        public void Setup()
        {
            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";

            _kernel = !string.IsNullOrWhiteSpace(apiKey)
                ? Kernel.CreateBuilder()
                    .AddOpenAIChatCompletion(model, apiKey)
                    .Build()
                : null!;

            _scaffoldGenerator = _kernel != null
                ? new TestScaffoldGenerator(_kernel, outputDirectory: "GeneratedTests")
                : null!;
        }

        /// <summary>
        /// Generate Zephyr test cases and TestGoal stubs from a manually provided user story.
        /// Update the storyText below with your own user story and run the test.
        /// </summary>
        [Test]
        public async Task GenerateTestsFromManualStory()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            // ── Paste your user story here ────────────────────────────────────────
            var storyText = @"
                As a registered user
                I want to be able to log in to the application using my email and password
                So that I can access my personalized dashboard and saved preferences

                Acceptance Criteria:
                - Given a valid email and password, the user is redirected to the dashboard
                - Given an invalid password, an error message is displayed
                - Given an unregistered email, an appropriate error message is shown
                - The login form should be accessible and support keyboard navigation
                - After 5 failed attempts the account should be temporarily locked
            ";
            // ─────────────────────────────────────────────────────────────────────

            var result = await _scaffoldGenerator.GenerateFromTextAsync(storyText, storyId: "MANUAL-001");

            Console.WriteLine($"\n=== SCAFFOLD COMPLETE ===");
            Console.WriteLine($"Generated {result.TestCases.Count} test case(s)");
            Console.WriteLine($"Zephyr CSV : {result.ZephyrCsvPath}");
            Console.WriteLine($"NUnit Stubs: {result.NUnitStubPath}");

            Assert.That(result.TestCases, Is.Not.Empty, "Should generate at least one test case");
            Assert.That(File.Exists(result.ZephyrCsvPath), Is.True, "Zephyr CSV should exist");
            Assert.That(File.Exists(result.NUnitStubPath), Is.True, "NUnit stub file should exist");
        }

        /// <summary>
        /// Fetch a user story directly from Jira by issue key and generate test cases and stubs.
        /// Requires JIRA_BASE_URL, JIRA_EMAIL, and JIRA_API_TOKEN environment variables.
        /// </summary>
        [Test]
        [Category("Integration")]
        [Explicit("Requires Jira API credentials — set JIRA_BASE_URL, JIRA_EMAIL, JIRA_API_TOKEN")]
        public async Task GenerateTestsFromJiraStory()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            // ── Set your Jira issue key here ──────────────────────────────────────
            var issueKey = "PROJ-123";
            // ─────────────────────────────────────────────────────────────────────

            JiraStoryFetcher fetcher;
            try
            {
                fetcher = new JiraStoryFetcher();
            }
            catch (InvalidOperationException ex)
            {
                Assert.Ignore($"Skipping: {ex.Message}");
                return;
            }

            Console.WriteLine($"\n=== FETCHING JIRA STORY: {issueKey} ===");
            var story = await fetcher.FetchStoryAsync(issueKey);

            Console.WriteLine($"Summary: {story.Summary}");
            Console.WriteLine($"Type: {story.StoryType} | Priority: {story.Priority}");

            Console.WriteLine($"\n=== GENERATING SCAFFOLDED TESTS ===");
            var result = await _scaffoldGenerator.GenerateFromJiraStoryAsync(story);

            Console.WriteLine($"\n=== SCAFFOLD COMPLETE ===");
            Console.WriteLine($"Generated {result.TestCases.Count} test case(s)");
            Console.WriteLine($"Zephyr CSV : {result.ZephyrCsvPath}");
            Console.WriteLine($"NUnit Stubs: {result.NUnitStubPath}");

            Assert.That(result.TestCases, Is.Not.Empty, "Should generate at least one test case");
            Assert.That(File.Exists(result.ZephyrCsvPath), Is.True, "Zephyr CSV should exist");
            Assert.That(File.Exists(result.NUnitStubPath), Is.True, "NUnit stub file should exist");
        }
    }
}