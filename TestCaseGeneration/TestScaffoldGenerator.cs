using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using OpenQA.Selenium;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Uses Semantic Kernel to generate both Zephyr test cases and NUnit test stubs
    /// from a Jira user story or plain-text story input.
    /// </summary>
    public class TestScaffoldGenerator
    {
        private readonly Kernel _kernel;
        private readonly ZephyrExporter _zephyrExporter;
        private readonly string _outputDirectory;

        public TestScaffoldGenerator(Kernel kernel, string outputDirectory = "GeneratedTests")
        {
            _kernel = kernel;
            _outputDirectory = outputDirectory;
            _zephyrExporter = new ZephyrExporter(outputDirectory);
            Directory.CreateDirectory(outputDirectory);
        }

        /// <summary>
        /// Analyses a live URL using Selenium, then generates Zephyr test cases
        /// and scaffolded TestGoal stubs based on what the agent discovers on the page.
        /// </summary>
        public async Task<ScaffoldResult> GenerateFromUrlAsync(string url, IWebDriver driver)
        {
            Console.WriteLine($"[TestScaffoldGenerator] Analysing URL: {url}");
            var analyzer = new UrlPageAnalyzer(driver);
            var analysis = analyzer.Analyse(url);

            Console.WriteLine($"[TestScaffoldGenerator] Page title: {analysis.PageTitle}");
            var storyId = "URL-" + new Uri(url).Host.Replace(".", "-");

            return await GenerateAsync(analysis.Summary, storyId, analysis.PageTitle);
        }

        /// <summary>
        /// Generates test cases and NUnit stubs from a JiraStory object.
        /// </summary>
        public async Task<ScaffoldResult> GenerateFromJiraStoryAsync(JiraStory story)
        {
            Console.WriteLine($"[TestScaffoldGenerator] Generating from Jira story: {story.IssueKey}");
            return await GenerateAsync(story.ToPromptText(), story.IssueKey, story.Summary);
        }

        /// <summary>
        /// Generates test cases and NUnit stubs from plain-text user story input.
        /// </summary>
        public async Task<ScaffoldResult> GenerateFromTextAsync(string storyText, string storyId = "MANUAL")
        {
            Console.WriteLine($"[TestScaffoldGenerator] Generating from manual story input.");
            return await GenerateAsync(storyText, storyId, storyText.Split('\n').First());
        }

        private async Task<ScaffoldResult> GenerateAsync(string storyText, string storyId, string summary)
        {
            // ── Step 1: Generate Zephyr test cases ───────────────────────────────
            var testCases = await GenerateZephyrTestCasesAsync(storyText, storyId);
            var csvPath = _zephyrExporter.Export(testCases, filePrefix: $"{storyId}_Zephyr");

            // ── Step 2: Generate NUnit test stubs ────────────────────────────────
            var stubCode = await GenerateNUnitStubsAsync(storyText, storyId, summary, testCases);
            var stubPath = WriteStubFile(stubCode, storyId);

            return new ScaffoldResult
            {
                StoryId = storyId,
                TestCases = testCases,
                ZephyrCsvPath = csvPath,
                NUnitStubPath = stubPath
            };
        }

        private async Task<List<ZephyrTestCase>> GenerateZephyrTestCasesAsync(string storyText, string storyId)
        {
            var jsonSchema =
                "[\n" +
                "  {\n" +
                "    \"Name\": \"Short descriptive test case name\",\n" +
                "    \"Objective\": \"What this test case verifies\",\n" +
                "    \"Precondition\": \"Any setup required before the test\",\n" +
                "    \"Status\": \"Draft\",\n" +
                "    \"Priority\": \"High | Medium | Low\",\n" +
                "    \"Component\": \"Component or feature name\",\n" +
                "    \"Labels\": \"comma,separated,labels\",\n" +
                "    \"TestSteps\": [\n" +
                "      \"Action description | Expected result\"\n" +
                "    ]\n" +
                "  }\n" +
                "]";

            var prompt =
                "You are a senior QA engineer. Given the following Jira user story, generate structured test cases for Zephyr Scale import.\n\n" +
                "## User Story\n" +
                storyText + "\n\n" +
                "## Instructions\n" +
                "- Generate between 3 and 6 test cases providing good coverage including happy path, edge cases, and negative scenarios\n" +
                "- Each TestStep must follow the format: \"Action | Expected Result\"\n" +
                "- Return ONLY a valid JSON array matching this structure, no explanation or markdown:\n" +
                jsonSchema;

            var result = await _kernel.InvokePromptAsync(prompt);
            var json = result.ToString().Trim();

            if (json.StartsWith("```"))
            {
                json = string.Join('\n', json.Split('\n').Skip(1));
                json = json[..json.LastIndexOf("```")].Trim();
            }

            var dtos = JsonSerializer.Deserialize<List<ZephyrTestCaseDto>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<ZephyrTestCaseDto>();

            return dtos.Select(dto => new ZephyrTestCase
            {
                Name = dto.Name,
                Objective = dto.Objective,
                Precondition = dto.Precondition,
                FolderPath = $"/Stories/{storyId}",
                Status = dto.Status,
                Priority = dto.Priority,
                Component = dto.Component,
                Labels = dto.Labels,
                TestSteps = dto.TestSteps
            }).ToList();
        }

        private async Task<string> GenerateNUnitStubsAsync(
            string storyText,
            string storyId,
            string summary,
            List<ZephyrTestCase> testCases)
        {
            var testCaseList = string.Join("\n", testCases.Select(tc =>
                $"- {tc.Name}: {tc.Objective} | Steps: {string.Join(", ", tc.TestSteps.Select(s => s.Split('|')[0].Trim()))}"));

            var exampleStub =
                "[Test]\n" +
                $"[Category(\"{storyId}\")]\n" +
                "[Explicit(\"Scaffolded from Jira story — configure goal and run\")]\n" +
                "public async Task UserCanLoginWithValidCredentials()\n" +
                "{\n" +
                "    var goal = new TestGoal\n" +
                "    {\n" +
                "        Scenario   = \"User logs in with valid credentials\",\n" +
                "        Objectives = new[]\n" +
                "        {\n" +
                "            \"Navigate to the login page\",\n" +
                "            \"Enter valid email and password\",\n" +
                "            \"Verify user is redirected to the dashboard\"\n" +
                "        },\n" +
                "        Context = new Dictionary<string, object>\n" +
                "        {\n" +
                "            [\"BaseUrl\"] = \"https://your-app.com\",\n" +
                "            [\"Topic\"]   = \"Login\"\n" +
                "        }\n" +
                "    };\n\n" +
                "    var result = await agenticExecutor.ExecuteGoal(goal, driver);\n" +
                "    Assert.That(result.Success, Is.True, result.FailureReason);\n" +
                "}";

            var prompt =
                "You are a senior C# automation engineer. Generate scaffolded NUnit test methods based on the following user story and test cases.\n\n" +
                "## User Story\n" +
                storyText + "\n\n" +
                "## Test Cases to Scaffold\n" +
                testCaseList + "\n\n" +
                "## Instructions\n" +
                $"- Generate a complete C# NUnit test class in the namespace SeleniumTestProject.Tests\n" +
                $"- Class name should be based on the story: {SanitizeClassName(summary)}Tests\n" +
                "- The class must have these private fields: IWebDriver driver, AgenticExecutor agenticExecutor\n" +
                "- Include a [SetUp] method that initializes ChromeDriver and AgenticExecutor with a mock token\n" +
                "- Include a [TearDown] method that calls driver?.Quit()\n" +
                $"- Each test method must use the TestGoal pattern — NOT Arrange/Act/Assert stubs\n" +
                $"- Add [Category(\"{storyId}\")] and [Explicit(\"Scaffolded from {storyId} — configure goal and run\")] to each test\n" +
                "- Each test method should have a descriptive PascalCase name\n" +
                "- Populate the TestGoal Scenario, Objectives, and Context based on the specific test case\n" +
                "- Objectives should be a string array of the test steps for that test case\n" +
                "- End each test with: var result = await agenticExecutor.ExecuteGoal(goal, driver); and the Assert\n" +
                "- Add XML summary comments describing what each test verifies\n" +
                "- Include usings: NUnit.Framework, System, System.Collections.Generic, System.Threading.Tasks, OpenQA.Selenium, OpenQA.Selenium.Chrome, SeleniumTestProject.Agentic\n" +
                "- Follow this exact pattern for each test method:\n" +
                exampleStub + "\n\n" +
                "- Return ONLY the complete C# class code, no explanation or markdown backticks";

            var result = await _kernel.InvokePromptAsync(prompt);
            var code = result.ToString().Trim();

            // Strip markdown fences if present
            if (code.StartsWith("```"))
            {
                code = string.Join('\n', code.Split('\n').Skip(1));
                code = code[..code.LastIndexOf("```")].Trim();
            }

            return code;
        }

        private string WriteStubFile(string code, string storyId)
        {
            var fileName = $"{storyId}_TestStubs.cs";
            var filePath = Path.Combine(_outputDirectory, fileName);
            File.WriteAllText(filePath, code, Encoding.UTF8);
            Console.WriteLine($"[TestScaffoldGenerator] NUnit stubs written to: {filePath}");
            return filePath;
        }

        private string SanitizeClassName(string input) =>
            new string(input
                .Split(' ', '-', '_')
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Select(w => char.ToUpper(w[0]) + w[1..])
                .SelectMany(w => w)
                .Where(c => char.IsLetterOrDigit(c))
                .ToArray());

        private class ZephyrTestCaseDto
        {
            public string Name { get; set; } = string.Empty;
            public string Objective { get; set; } = string.Empty;
            public string Precondition { get; set; } = string.Empty;
            public string Status { get; set; } = "Draft";
            public string Priority { get; set; } = "Medium";
            public string Component { get; set; } = string.Empty;
            public string Labels { get; set; } = string.Empty;
            public List<string> TestSteps { get; set; } = new();
        }
    }

    /// <summary>
    /// Result returned after scaffolding — contains paths to both output files.
    /// </summary>
    public class ScaffoldResult
    {
        public string StoryId { get; set; } = string.Empty;
        public List<ZephyrTestCase> TestCases { get; set; } = new();
        public string ZephyrCsvPath { get; set; } = string.Empty;
        public string NUnitStubPath { get; set; } = string.Empty;
    }
}
