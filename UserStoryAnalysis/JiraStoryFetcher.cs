using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Fetches user stories from Jira using the Jira REST API.
    /// Requires JIRA_BASE_URL, JIRA_EMAIL, and JIRA_API_TOKEN environment variables.
    /// </summary>
    public class JiraStoryFetcher
    {
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;

        public JiraStoryFetcher()
        {
            _baseUrl = Environment.GetEnvironmentVariable("JIRA_BASE_URL")?.TrimEnd('/')
                ?? throw new InvalidOperationException("JIRA_BASE_URL environment variable is not set.");

            var email = Environment.GetEnvironmentVariable("JIRA_EMAIL")
                ?? throw new InvalidOperationException("JIRA_EMAIL environment variable is not set.");
            var apiToken = Environment.GetEnvironmentVariable("JIRA_API_TOKEN")
                ?? throw new InvalidOperationException("JIRA_API_TOKEN environment variable is not set.");

            _httpClient = new HttpClient();

            var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{apiToken}"));
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", credentials);
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        /// Fetches a Jira issue by key (e.g. "PROJ-123") and returns it as a JiraStory.
        /// </summary>
        public async Task<JiraStory> FetchStoryAsync(string issueKey)
        {
            var url = $"{_baseUrl}/rest/api/3/issue/{issueKey}";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"Jira API error for {issueKey} ({response.StatusCode}): {error}");
            }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var fields = doc.RootElement.GetProperty("fields");

            return new JiraStory
            {
                IssueKey = issueKey,
                Summary = GetString(fields, "summary"),
                Description = ExtractDescription(fields),
                AcceptanceCriteria = ExtractAcceptanceCriteria(fields),
                StoryType = GetString(fields, "issuetype", "name"),
                Priority = GetString(fields, "priority", "name")
            };
        }

        // Jira descriptions use Atlassian Document Format (ADF) — extract plain text
        private string ExtractDescription(JsonElement fields)
        {
            try
            {
                if (fields.TryGetProperty("description", out var desc) &&
                    desc.ValueKind != JsonValueKind.Null)
                {
                    return FlattenAdf(desc);
                }
            }
            catch { /* ignore parse errors */ }
            return string.Empty;
        }

        // Acceptance criteria is often stored in a custom field — try common field names
        private string ExtractAcceptanceCriteria(JsonElement fields)
        {
            var candidateFields = new[] { "customfield_10016", "customfield_10014", "customfield_10028" };
            foreach (var field in candidateFields)
            {
                try
                {
                    if (fields.TryGetProperty(field, out var val) &&
                        val.ValueKind != JsonValueKind.Null)
                    {
                        return val.ValueKind == JsonValueKind.Object
                            ? FlattenAdf(val)
                            : val.GetString() ?? string.Empty;
                    }
                }
                catch { /* try next field */ }
            }
            return string.Empty;
        }

        // Recursively extract plain text from Atlassian Document Format JSON
        private string FlattenAdf(JsonElement node)
        {
            var sb = new StringBuilder();
            if (node.ValueKind == JsonValueKind.Object)
            {
                if (node.TryGetProperty("text", out var text))
                    sb.Append(text.GetString());

                if (node.TryGetProperty("content", out var content))
                    foreach (var child in content.EnumerateArray())
                        sb.AppendLine(FlattenAdf(child));
            }
            return sb.ToString().Trim();
        }

        private string GetString(JsonElement element, string property, string? nested = null)
        {
            try
            {
                if (element.TryGetProperty(property, out var prop))
                {
                    if (nested != null && prop.ValueKind == JsonValueKind.Object)
                        return prop.TryGetProperty(nested, out var inner) ? inner.GetString() ?? "" : "";
                    return prop.GetString() ?? "";
                }
            }
            catch { /* ignore */ }
            return string.Empty;
        }
    }

    /// <summary>
    /// Represents a Jira user story with all fields needed for test case generation.
    /// </summary>
    public class JiraStory
    {
        public string IssueKey { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string AcceptanceCriteria { get; set; } = string.Empty;
        public string StoryType { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;

        /// <summary>
        /// Returns a plain-text representation suitable for use in an AI prompt.
        /// </summary>
        public string ToPromptText() =>
            $"Issue Key: {IssueKey}\n" +
            $"Summary: {Summary}\n" +
            $"Type: {StoryType} | Priority: {Priority}\n\n" +
            $"Description:\n{Description}\n\n" +
            $"Acceptance Criteria:\n{AcceptanceCriteria}";
    }
}
