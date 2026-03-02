using System.Collections.Generic;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Represents a Zephyr Scale test case for CSV import.
    /// Field names map directly to Zephyr's standard CSV import columns.
    /// </summary>
    public class ZephyrTestCase
    {
        public string Name { get; set; } = string.Empty;
        public string Objective { get; set; } = string.Empty;
        public string Precondition { get; set; } = string.Empty;
        public string FolderPath { get; set; } = string.Empty;
        public string Status { get; set; } = "Draft";
        public string Priority { get; set; } = "Medium";
        public string Component { get; set; } = string.Empty;
        public string Labels { get; set; } = string.Empty;

        // Test steps — each step is pipe-delimited: "Action | Expected Result"
        public List<string> TestSteps { get; set; } = new();
    }
}