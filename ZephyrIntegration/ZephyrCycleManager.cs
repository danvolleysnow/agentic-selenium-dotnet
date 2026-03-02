using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Orchestrates the full Zephyr Scale test cycle workflow:
    ///   1. Create a test cycle
    ///   2. Create test cases from AI-generated ZephyrTestCase objects
    ///   3. Link each test case to the cycle
    ///   4. Update execution results after test runs
    ///
    /// This closes the full loop from test generation to test management —
    /// no manual Zephyr work required.
    /// </summary>
    public class ZephyrCycleManager
    {
        private readonly ZephyrApiClient _client;

        public ZephyrCycleManager(ZephyrApiClient client)
        {
            _client = client;
        }

        /// <summary>
        /// Creates a full test cycle from a list of AI-generated test cases.
        /// Returns a ZephyrCycleResult containing the cycle key and all execution IDs
        /// mapped by test case name for later result updates.
        /// </summary>
        public async Task<ZephyrCycleResult> CreateCycleFromTestCasesAsync(
            string cycleName,
            List<ZephyrTestCase> testCases,
            string cycleDescription = "")
        {
            Console.WriteLine($"\n[ZephyrCycleManager] Creating test cycle: {cycleName}");

            // ── Step 1: Create the test cycle ─────────────────────────────────
            var cycleKey = await _client.CreateTestCycleAsync(cycleName, cycleDescription);

            var result = new ZephyrCycleResult
            {
                CycleKey    = cycleKey,
                CycleName   = cycleName
            };

            // ── Step 2: Create each test case and link to the cycle ────────────
            foreach (var testCase in testCases)
            {
                try
                {
                    var testCaseKey  = await _client.CreateTestCaseAsync(testCase);
                    var executionId  = await _client.LinkTestCaseToCycleAsync(cycleKey, testCaseKey);

                    result.Executions.Add(new ZephyrExecution
                    {
                        TestCaseName = testCase.Name,
                        TestCaseKey  = testCaseKey,
                        ExecutionId  = executionId,
                        Status       = "Not Executed"
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ZephyrCycleManager] Failed to add '{testCase.Name}': {ex.Message}");
                }
            }

            Console.WriteLine($"[ZephyrCycleManager] Cycle {cycleKey} created with {result.Executions.Count}/{testCases.Count} test case(s) linked.");
            return result;
        }

        /// <summary>
        /// Updates execution results for a cycle after tests have run.
        /// Pass a dictionary of test case name → "Pass" | "Fail" | "Blocked" | "Not Executed".
        /// </summary>
        public async Task UpdateExecutionResultsAsync(
            ZephyrCycleResult cycleResult,
            Dictionary<string, string> results)
        {
            Console.WriteLine($"\n[ZephyrCycleManager] Updating execution results for cycle: {cycleResult.CycleKey}");

            foreach (var execution in cycleResult.Executions)
            {
                if (results.TryGetValue(execution.TestCaseName, out var status))
                {
                    try
                    {
                        var comment = status == "Fail"
                            ? "Test failed — review execution log for details"
                            : $"Execution completed with status: {status}";

                        await _client.UpdateExecutionResultAsync(execution.ExecutionId, status, comment);
                        execution.Status = status;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[ZephyrCycleManager] Failed to update '{execution.TestCaseName}': {ex.Message}");
                    }
                }
                else
                {
                    Console.WriteLine($"[ZephyrCycleManager] No result provided for '{execution.TestCaseName}' — leaving as Not Executed");
                }
            }
        }

        /// <summary>
        /// Convenience method — marks all executions in a cycle as Passed.
        /// Useful after a successful automated test run.
        /// </summary>
        public async Task MarkAllPassedAsync(ZephyrCycleResult cycleResult, string comment = "Automated test run passed")
        {
            foreach (var execution in cycleResult.Executions)
            {
                try
                {
                    await _client.UpdateExecutionResultAsync(execution.ExecutionId, "Pass", comment);
                    execution.Status = "Pass";
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ZephyrCycleManager] Failed to mark '{execution.TestCaseName}' as passed: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Maps an AgenticResult to Zephyr execution results and updates the cycle.
        /// Pass = agenticResult.Success, Fail = !agenticResult.Success.
        /// </summary>
        public async Task UpdateFromAgenticResultAsync(
            ZephyrCycleResult cycleResult,
            SeleniumTestProject.Agentic.AgenticResult agenticResult)
        {
            var status  = agenticResult.Success ? "Pass" : "Fail";
            var comment = agenticResult.Success
                ? $"Agentic test passed. Steps executed: {string.Join(", ", agenticResult.ExecutedSteps)}"
                : $"Agentic test failed: {agenticResult.FailureReason}";

            foreach (var execution in cycleResult.Executions)
            {
                try
                {
                    await _client.UpdateExecutionResultAsync(execution.ExecutionId, status, comment);
                    execution.Status = status;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ZephyrCycleManager] Failed to update '{execution.TestCaseName}': {ex.Message}");
                }
            }
        }
    }

    // ── Result models ─────────────────────────────────────────────────────────

    /// <summary>
    /// Holds the outcome of a CreateCycleFromTestCasesAsync call —
    /// cycle key and all linked executions for later result updates.
    /// </summary>
    public class ZephyrCycleResult
    {
        public string CycleKey              { get; set; } = string.Empty;
        public string CycleName             { get; set; } = string.Empty;
        public List<ZephyrExecution> Executions { get; set; } = new();
    }

    public class ZephyrExecution
    {
        public string TestCaseName { get; set; } = string.Empty;
        public string TestCaseKey  { get; set; } = string.Empty;
        public string ExecutionId  { get; set; } = string.Empty;
        public string Status       { get; set; } = "Not Executed";
    }
}
