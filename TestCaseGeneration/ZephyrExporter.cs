using System.Globalization;
using System.IO;
using System.Collections.Generic;
using System;
using System.Linq;
using CsvHelper;
using CsvHelper.Configuration;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Exports AI-generated test cases to a Zephyr Scale-compatible CSV import file.
    /// </summary>
    public class ZephyrExporter
    {
        private readonly string _outputDirectory;

        public ZephyrExporter(string outputDirectory = "ZephyrExports")
        {
            _outputDirectory = outputDirectory;
            Directory.CreateDirectory(_outputDirectory);
        }

        /// <summary>
        /// Writes a list of test cases to a timestamped CSV file ready for Zephyr import.
        /// </summary>
        public string Export(IEnumerable<ZephyrTestCase> testCases, string filePrefix = "ZephyrImport")
        {
            var fileName = $"{filePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var filePath = Path.Combine(_outputDirectory, fileName);

            var records = testCases.SelectMany(tc => FlattenToRows(tc)).ToList();

            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true
            };

            using var writer = new StreamWriter(filePath);
            using var csv = new CsvWriter(writer, config);

            // Write Zephyr standard headers
            csv.WriteField("Name");
            csv.WriteField("Objective");
            csv.WriteField("Precondition");
            csv.WriteField("Folder");
            csv.WriteField("Status");
            csv.WriteField("Priority");
            csv.WriteField("Component");
            csv.WriteField("Labels");
            csv.WriteField("Test Step");
            csv.WriteField("Test Step Expected Result");
            csv.NextRecord();

            foreach (var row in records)
            {
                csv.WriteField(row.Name);
                csv.WriteField(row.Objective);
                csv.WriteField(row.Precondition);
                csv.WriteField(row.Folder);
                csv.WriteField(row.Status);
                csv.WriteField(row.Priority);
                csv.WriteField(row.Component);
                csv.WriteField(row.Labels);
                csv.WriteField(row.StepAction);
                csv.WriteField(row.StepExpectedResult);
                csv.NextRecord();
            }

            Console.WriteLine($"[ZephyrExporter] Exported {testCases.Count()} test case(s) to: {filePath}");
            return filePath;
        }

        /// <summary>
        /// Zephyr CSV format requires one row per test step, repeating test case metadata on each row.
        /// </summary>
        private IEnumerable<ZephyrCsvRow> FlattenToRows(ZephyrTestCase tc)
        {
            if (!tc.TestSteps.Any())
            {
                yield return new ZephyrCsvRow(tc, string.Empty, string.Empty);
                yield break;
            }

            foreach (var step in tc.TestSteps)
            {
                // Steps are stored as "Action | Expected Result"
                var parts = step.Split('|', 2);
                var action = parts[0].Trim();
                var expected = parts.Length > 1 ? parts[1].Trim() : string.Empty;
                yield return new ZephyrCsvRow(tc, action, expected);
            }
        }

        private record ZephyrCsvRow(
            ZephyrTestCase TestCase,
            string StepAction,
            string StepExpectedResult)
        {
            public string Name => TestCase.Name;
            public string Objective => TestCase.Objective;
            public string Precondition => TestCase.Precondition;
            public string Folder => TestCase.FolderPath;
            public string Status => TestCase.Status;
            public string Priority => TestCase.Priority;
            public string Component => TestCase.Component;
            public string Labels => TestCase.Labels;
        }
    }
}