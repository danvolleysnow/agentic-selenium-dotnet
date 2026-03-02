using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.SemanticKernel;
using System.Text.Json;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Uses Semantic Kernel to dynamically generate Zephyr test cases from a test goal.
    /// The AI agent reasons about the scenario and produces structured test case data
    /// including objectives, preconditions, and step-by-step test steps.
    /// </summary>
    public class ZephyrTestCaseGenerator
    {
        private readonly Kernel _kernel;

        public ZephyrTestCaseGenerator(Kernel kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// Generates one or more Zephyr test cases from a plain-English test goal.
        /// </summary>
        /// <param name="scenario">High-level description of what is being tested</param>
        /// <param name="objectives">What the test should verify</param>
        /// <param name="context">Additional context (environment, user state, etc.)</param>
        /// <param name="folderPath">Zephyr folder path for organisation (e.g. "/Wikipedia/Search")</param>
        public async Task<List<ZephyrTestCase>> GenerateAsync(
            string scenario,
            string objectives,
            string context,
            string folderPath = "/Automated")
        {
            // Keep the JSON schema example in a plain string to avoid curly brace escaping issues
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
                "      \"Navigate to the page | Page loads successfully\",\n" +
                "      \"Enter search term | Search field accepts input\",\n" +
                "      \"Click the Search button | Results page is displayed\"\n" +
                "    ]\n" +
                "  }\n" +
                "]";

            var prompt =
                "You are a senior QA engineer generating structured test cases for import into Zephyr Scale.\n\n" +
                "Given the following test goal, generate a list of test cases in JSON format.\n\n" +
                "## Test Goal\n" +
                $"Scenario:   {scenario}\n" +
                $"Objectives: {objectives}\n" +
                $"Context:    {context}\n\n" +
                "## Output Format\n" +
                "Return ONLY a valid JSON array matching this structure:\n" +
                jsonSchema + "\n\n" +
                "Each TestStep must follow the format: \"Action | Expected Result\"\n" +
                "Generate between 2 and 5 test cases that provide good coverage of the scenario.\n" +
                "Return only the JSON array, no explanation or markdown.";

            var result = await _kernel.InvokePromptAsync(prompt);
            var json = result.ToString().Trim();

            // Strip any accidental markdown code fences
            if (json.StartsWith("```"))
            {
                json = string.Join('\n', json.Split('\n').Skip(1));
                json = json[..json.LastIndexOf("```")].Trim();
            }

            var generated = JsonSerializer.Deserialize<List<ZephyrTestCaseDto>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<ZephyrTestCaseDto>();

            return generated.Select(dto => new ZephyrTestCase
            {
                Name = dto.Name,
                Objective = dto.Objective,
                Precondition = dto.Precondition,
                FolderPath = folderPath,
                Status = dto.Status,
                Priority = dto.Priority,
                Component = dto.Component,
                Labels = dto.Labels,
                TestSteps = dto.TestSteps
            }).ToList();
        }

        // Internal DTO to deserialize the AI response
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
}