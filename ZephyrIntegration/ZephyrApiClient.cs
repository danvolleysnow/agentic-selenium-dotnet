using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Wraps the Zephyr Scale REST API for creating test cycles, linking test cases,
    /// and posting execution results.
    ///
    /// Requires the following environment variables:
    ///   ZEPHYR_BASE_URL   — e.g. https://api.zephyrscale.smartbear.com/v2
    ///   ZEPHYR_API_TOKEN  — Zephyr Scale API token
    ///   ZEPHYR_PROJECT_KEY — Jira project key e.g. PROJ
    /// </summary>
    public class ZephyrApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _projectKey;

        public ZephyrApiClient()
        {
            _baseUrl    = (Environment.GetEnvironmentVariable("ZEPHYR_BASE_URL")
                ?? throw new InvalidOperationException("ZEPHYR_BASE_URL environment variable is not set.")).TrimEnd('/');

            _projectKey = Environment.GetEnvironmentVariable("ZEPHYR_PROJECT_KEY")
                ?? throw new InvalidOperationException("ZEPHYR_PROJECT_KEY environment variable is not set.");

            var apiToken = Environment.GetEnvironmentVariable("ZEPHYR_API_TOKEN")
                ?? throw new InvalidOperationException("ZEPHYR_API_TOKEN environment variable is not set.");

            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", apiToken);
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        // ── Test Cycles ───────────────────────────────────────────────────────

        /// <summary>
        /// Creates a new test cycle in Zephyr Scale and returns its key.
        /// </summary>
        public async Task<string> CreateTestCycleAsync(string name, string description = "", string folderId = "")
        {
            var payload = new Dictionary<string, object>
            {
                ["projectKey"] = _projectKey,
                ["name"]       = name,
                ["description"] = description,
                ["statusName"] = "Not Executed"
            };

            if (!string.IsNullOrWhiteSpace(folderId))
                payload["folderId"] = folderId;

            var response = await PostAsync("/testcycles", payload);
            var key      = response.GetProperty("key").GetString()
                ?? throw new Exception("Zephyr did not return a cycle key.");

            Console.WriteLine($"[ZephyrApiClient] Created test cycle: {key}");
            return key;
        }

        // ── Test Cases ────────────────────────────────────────────────────────

        /// <summary>
        /// Creates a test case in Zephyr Scale and returns its key.
        /// </summary>
        public async Task<string> CreateTestCaseAsync(ZephyrTestCase testCase)
        {
            var steps = new List<object>();
            foreach (var step in testCase.TestSteps)
            {
                var parts = step.Split('|', 2);
                steps.Add(new
                {
                    description    = parts[0].Trim(),
                    expectedResult = parts.Length > 1 ? parts[1].Trim() : ""
                });
            }

            var payload = new Dictionary<string, object>
            {
                ["projectKey"]  = _projectKey,
                ["name"]        = testCase.Name,
                ["objective"]   = testCase.Objective,
                ["precondition"] = testCase.Precondition,
                ["statusName"]  = testCase.Status,
                ["priorityName"] = testCase.Priority,
                ["labels"]      = testCase.Labels.Split(',', StringSplitOptions.RemoveEmptyEntries),
                ["testScript"]  = new { type = "STEP_BY_STEP", steps }
            };

            if (!string.IsNullOrWhiteSpace(testCase.FolderPath))
                payload["folderPath"] = testCase.FolderPath;

            var response = await PostAsync("/testcases", payload);
            var key      = response.GetProperty("key").GetString()
                ?? throw new Exception("Zephyr did not return a test case key.");

            Console.WriteLine($"[ZephyrApiClient] Created test case: {key} — {testCase.Name}");
            return key;
        }

        // ── Test Executions ───────────────────────────────────────────────────

        /// <summary>
        /// Links a test case to a test cycle and returns the execution ID.
        /// </summary>
        public async Task<string> LinkTestCaseToCycleAsync(string cycleKey, string testCaseKey)
        {
            var payload = new Dictionary<string, object>
            {
                ["projectKey"]   = _projectKey,
                ["testCycleKey"] = cycleKey,
                ["testCaseKey"]  = testCaseKey,
                ["statusName"]   = "Not Executed"
            };

            var response = await PostAsync("/testexecutions", payload);
            var id       = response.GetProperty("id").GetString()
                ?? throw new Exception("Zephyr did not return an execution ID.");

            Console.WriteLine($"[ZephyrApiClient] Linked {testCaseKey} to cycle {cycleKey} — execution ID: {id}");
            return id;
        }

        /// <summary>
        /// Updates the execution result for a linked test case.
        /// Status values: "Pass", "Fail", "Not Executed", "In Progress", "Blocked"
        /// </summary>
        public async Task UpdateExecutionResultAsync(string executionId, string status, string comment = "")
        {
            var payload = new Dictionary<string, object>
            {
                ["statusName"] = status,
                ["comment"]    = comment
            };

            await PutAsync($"/testexecutions/{executionId}", payload);
            Console.WriteLine($"[ZephyrApiClient] Updated execution {executionId} → {status}");
        }

        // ── HTTP Helpers ──────────────────────────────────────────────────────

        private async Task<JsonElement> PostAsync(string endpoint, object payload)
        {
            var json     = JsonSerializer.Serialize(payload);
            var content  = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}{endpoint}", content);

            await EnsureSuccessAsync(response);
            var body = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(body).RootElement;
        }

        private async Task PutAsync(string endpoint, object payload)
        {
            var json     = JsonSerializer.Serialize(payload);
            var content  = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PutAsync($"{_baseUrl}{endpoint}", content);
            await EnsureSuccessAsync(response);
        }

        private async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                throw new Exception($"Zephyr API error ({response.StatusCode}): {body}");
            }
        }
    }
}
