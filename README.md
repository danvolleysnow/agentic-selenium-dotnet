# 🤖 Agentic Test Automation Framework

> An AI-powered test automation framework that reasons about high-level objectives — autonomously generating test cases, creating Page Object Models, and executing intelligent test strategies using Semantic Kernel and C#/NUnit.

---

## 🚀 Overview

Traditional test automation relies on hardcoded selectors and brittle scripts. This framework takes a different approach: give it a **goal**, and it figures out how to test it.

Built as a portfolio project to demonstrate the next evolution of QA engineering — where AI agents handle the heavy lifting of test design, element discovery, and execution planning.

---

## ✨ Key Features

- **AgenticExecutor** — accepts high-level test objectives and autonomously builds an execution plan - Agentics.mp4
- **PomGenerator** — automatically discovers page elements with selectors and generates a ready-to-use Page Object Model class
- **Semantic Element Discovery** — finds UI elements by meaning, not brittle CSS/XPath selectors
- **Zephyr Integration** — generates Zephyr Scale CSV import files with test cases, steps, and execution results - GenerateTestsFromUserStory.mp4
- **Jira Story → Test Scaffold** — takes a Jira user story (via API or plain text) and generates both Zephyr test cases and scaffolded NUnit test stubs automatically
- **URL Analysis → Test Scaffold** — point the agent at any live URL and it analyses the page structure to suggest test cases and generate TestGoal stubs automatically - GenerateTestsFromURL.mp4
- **Zephyr API Integration** — creates test cycles, links test cases, and posts execution results directly to Zephyr Scale via REST API — no manual Zephyr work required
- **WizardReconAgent** — navigates any multi-step wizard with random data, capturing screenshots and full field metadata (options, dropdowns, radios) into an HTML report
- **WizardExecutor** — runs targeted wizard test scenarios using per-step TestGoal definitions, passing context forward between steps
- **AI Visual Testing** — captures baseline and execution screenshots per page navigation, uses AI vision to compare them and report layout differences, missing elements, error messages, and accessibility issues with a confidence score - VisualTesting.mp4

---

## 🛠️ Tech Stack

| Technology | Role |
|---|---|
| **C# / NUnit** | Core test framework and test runner |
| **Microsoft Semantic Kernel** | AI orchestration and agent reasoning |
| **OpenAI (gpt-4o-mini)** | LLM backbone for intelligent decision-making |
| **Selenium** | Browser automation and element interaction |
| **Jira REST API** | User story ingestion for test generation |
| **Zephyr Scale** | Test case and execution management |

---

## 📁 Project Structure

```
SeleniumTestProject/
├── Agentic/
│   ├── AgenticExecutor.cs           # High-level objective executor
│   ├── WizardReconAgent.cs          # Recon agent — maps wizard steps, captures screenshots + metadata
│   ├── WizardExecutor.cs            # Executes targeted wizard flows using per-step TestGoals
│   └── VisualTestingAgent.cs        # AI visual regression — baseline capture + execution analysis
├── TestCaseGeneration/
│   ├── JiraStoryFetcher.cs          # Fetches user stories from Jira API
│   ├── TestScaffoldGenerator.cs     # Generates Zephyr CSV + TestGoal stubs
│   ├── UrlPageAnalyzer.cs           # Analyses live URLs for test suggestions
│   ├── ZephyrApiClient.cs           # Zephyr Scale REST API wrapper
│   ├── ZephyrCycleManager.cs        # Creates cycles, links cases, posts results
│   ├── ZephyrTestCaseGenerator.cs   # Generates structured Zephyr test cases via AI
│   ├── ZephyrExporter.cs            # Writes Zephyr-compatible CSV import files
│   └── ZephyrTestCase.cs            # Zephyr test case model
├── Tests/
│   ├── WikipediaResearchTests.cs    # Demo: agentic research + Zephyr export
│   ├── JiraStoryTests.cs            # Demo: Jira story → test scaffold
│   ├── UrlAnalysisTests.cs          # Demo: URL analysis → test scaffold
│   ├── WizardTests.cs               # Demo: wizard recon + targeted execution
│   └── VisualTestingTests.cs        # Demo: AI visual regression testing
└── README.md
```

---

## ⚡ Getting Started

### Prerequisites

- .NET 10 SDK
- OpenAI API key ([platform.openai.com](https://platform.openai.com))
- VS Code or Visual Studio 2022

### Setup

```bash
# Clone the repo
git clone https://github.com/YOUR_USERNAME/YOUR_REPO_NAME.git
cd YOUR_REPO_NAME

# Restore dependencies
dotnet restore
```

### Configure Environment Variables

A sample settings file is included in the repo — copy it and fill in your values:

```bash
cp tests.runsettings_sample tests.runsettings
```

> **Note:** `tests.runsettings` is in `.gitignore` — your API keys will never be committed. Only the sample file is checked in.

The sample contains all the environment variables the framework supports:

```xml
<RunSettings>
  <RunConfiguration>
    <EnvironmentVariables>
      <!-- Required for AI-powered tests -->
      <OPENAI_API_KEY>your-key-here</OPENAI_API_KEY>
      <OPENAI_MODEL>gpt-4o-mini</OPENAI_MODEL>

      <!-- Required only for Jira integration -->
      <JIRA_BASE_URL>https://yourcompany.atlassian.net</JIRA_BASE_URL>
      <JIRA_EMAIL>you@example.com</JIRA_EMAIL>
      <JIRA_API_TOKEN>your-jira-token</JIRA_API_TOKEN>

      <!-- Required only for Zephyr API integration -->
      <ZEPHYR_BASE_URL>https://api.zephyrscale.smartbear.com/v2</ZEPHYR_BASE_URL>
      <ZEPHYR_PROJECT_KEY>PROJ</ZEPHYR_PROJECT_KEY>
      <ZEPHYR_API_TOKEN>your-zephyr-token</ZEPHYR_API_TOKEN>
    </EnvironmentVariables>
  </RunConfiguration>
</RunSettings>
```

---

## 🧠 How It Works

### Traditional Approach vs. Agentic Approach

With a **traditional automation framework**, an engineer must:
1. Manually navigate to the page and collect all UI elements
2. Hand-code those elements and selectors into a Page Object Model class
3. Decide what scenarios to test
4. Write all the test execution code by hand

This is time-consuming, brittle, and doesn't scale.

---

### Step 1 — Generate Your Page Objects

Use **`GeneratePOM`** to automatically discover page elements with their selectors and generate a ready-to-use Page Object Model class:

```csharp
// Discovers elements AND generates a ready-to-use POM class
await GeneratePOM(url);
```

---

### Step 2 — Define Your Test Goal in Plain English

No more writing test execution code. Instead, create a plan using the **`ExecuteGoal`** method in `WikipediaResearchTests`. Define your goal using three simple fields:

```csharp
var goal = new TestGoal
{
    Scenario   = "User searches for a product and adds it to the cart",
    Objectives = new[] {
        "Search for 'Selenium' and verify results appear",
        "Verify the article title matches the search term"
    },
    Context = new Dictionary<string, object>
    {
        ["BaseUrl"] = "https://en.wikipedia.org",
        ["Topic"]   = "Selenium"
    }
};
```

---

### Step 3 — Let the Agent Execute It

The `AgenticExecutor` reasons about your goal, maps it to the discovered page elements, and executes the test — no hand-written test code required. Results are saved to `Tests/Results/` as JSON.

```csharp
var result = await agenticExecutor.ExecuteGoal(goal, driver);
```

---

### Step 4 — Generate Zephyr Test Cases & Export to CSV

After the agentic goal executes, the framework uses the AI agent to generate structured Zephyr test cases from the same goal and exports them to a CSV file ready for import into Zephyr Scale.

Run **`ExploreTestAutomationHistory_AndExportToZephyr`** from Test Explorer. Output is written to:

```
bin/Debug/net10.0/ZephyrExports/Wikipedia_TestAutomation_20260227_155731.csv
```

Import directly into Zephyr Scale via **Test Cases → Import**.

---

### Step 5 — Generate Tests from a Jira User Story

The most powerful feature — take a Jira user story and let the AI agent generate both a Zephyr CSV import file **and** scaffolded NUnit test stubs in one step.

**Option A: Paste the story manually** — run `GenerateTestsFromManualStory` in `JiraStoryTests.cs`. Just update the `storyText` variable with your story and run it. No Jira credentials needed.

**Option B: Fetch from Jira** — run `GenerateTestsFromJiraStory`, set your issue key, and the framework fetches the story including acceptance criteria directly from the Jira API.

Both options produce two output files in `bin/Debug/net10.0/GeneratedTests/`:

```
PROJ-123_Zephyr_20260227_160000.csv   ← ready to import into Zephyr Scale
PROJ-123_TestStubs.cs                 ← scaffolded NUnit test class
```

The generated NUnit stubs use the same `TestGoal` / `AgenticExecutor` pattern used throughout the framework — just fill in the `BaseUrl` and run:

```csharp
[Test]
[Category("PROJ-123")]
[Explicit("Scaffolded from PROJ-123 — configure goal and run")]
public async Task UserCanLoginWithValidCredentials()
{
    var goal = new TestGoal
    {
        Scenario   = "User logs in with valid credentials",
        Objectives = new[]
        {
            "Navigate to the login page",
            "Enter valid email and password",
            "Verify user is redirected to the dashboard"
        },
        Context = new Dictionary<string, object>
        {
            ["BaseUrl"] = "https://your-app.com",
            ["Topic"]   = "Login"
        }
    };

    var result = await agenticExecutor.ExecuteGoal(goal, driver);
    Assert.That(result.Success, Is.True, result.FailureReason);
}
```

---

### Step 6 — Generate Tests by Analysing a Live URL

No user story? No problem. Point the framework at any URL and the agent navigates to the page using Selenium, analyses everything it finds — forms, inputs, buttons, navigation links, and page sections — then uses the AI to suggest what should be tested and generates both a Zephyr CSV and scaffolded TestGoal stubs.

Run any of the tests in **`UrlAnalysisTests.cs`**:

- **`GenerateTestsFromUrl_SauceDemoLogin`** — ready to run out of the box against the SauceDemo test site
- **`GenerateTestsFromUrl_Wikipedia`** — analyses Wikipedia's homepage
- **`GenerateTestsFromUrl_Custom`** — just update the `url` variable to point at your own application

All three entry points — Jira story, manual text, and URL analysis — feed into the same `TestScaffoldGenerator` pipeline and produce the same two output files:

```
GeneratedTests/URL-www-saucedemo-com_Zephyr_20260227_161500.csv
GeneratedTests/URL-www-saucedemo-com_TestStubs.cs
```

---

### AI Visual Regression Testing

Traditional visual testing tools like Applitools are expensive and require separate infrastructure. This framework builds lightweight AI-powered visual regression directly into your test suite.

**Phase 1 — Capture Baseline** (`CaptureBaseline_SauceDemoCheckout`)

Run once to establish the known-good reference. The agent navigates each page and saves a screenshot per navigation:

```
VisualTesting/SauceDemo/Baseline/
├── 01_login.png
├── 02_inventory.png
├── 03_cart.png
├── 04_checkoutinfo.png
├── 05_checkoutsummary.png
└── 06_orderconfirmation.png
```

**Phase 2 — Execute & Analyse** (`ExecuteAndAnalyse_SauceDemoCheckout`)

Run against any build. The agent captures the same pages, sends each baseline/execution pair to the AI vision model, and gets back structured findings:

```csharp
// Called after each page navigation in your test
await agent.CaptureAndAnalyseAsync("02_Inventory");
```

The AI reports on four categories for every page:
- **Layout** — shifts, misaligned elements, broken styling
- **Missing/Unexpected Elements** — buttons, content, or sections that appeared or disappeared
- **Error Messages** — any visible errors or warnings on the page
- **Accessibility Issues** — contrast, missing labels, structural problems

Each finding includes a severity (Critical / High / Medium / Low) and a confidence score. Results are compiled into a self-contained HTML report:

```
VisualTesting/SauceDemo/visual_report.html
```

The report shows baseline and execution screenshots side by side with all AI findings listed below each page pair — making it immediately clear what changed and how significant it is.

---

### Step 7 — Wizard Recon & Targeted Execution

Multi-step wizard automation is notoriously brittle with traditional frameworks. This framework handles it in two phases:

**Phase 1 — Recon** (`WizardReconAgent`)

Run `ReconWizard_SauceDemo` or `ReconWizard_Custom` and the agent navigates the entire wizard using random valid data, capturing on every step:

- A screenshot of the page
- Every field with its type, label, and required status
- All available options for dropdowns, radio buttons, and checkboxes
- All buttons and their labels

For pages that require non-standard navigation (like adding a product to cart before proceeding), provide explicit `NavigationSteps` keyed by partial URL — supporting multi-action sequences separated by `|`:

```csharp
NavigationSteps = new Dictionary<string, string>
{
    ["inventory"]         = ".btn_add_to_cart_container button | .shopping_cart_link",
    ["cart"]              = "#checkout",
    ["checkout-step-one"] = "#first-name | #last-name | #postal-code | #continue",
    ["checkout-step-two"] = "#finish"
}
```

Everything is written to a self-contained HTML report:

```
WizardRecon/
├── step01_Login.png
├── step01_Login.json
├── step02_Inventory.png
├── step02_Inventory.json
├── step03_Cart.png
├── step03_Cart.json
└── wizard_summary.html     ← screenshot + field metadata side by side
```

**Phase 2 — Execute** (`WizardExecutor`)

Using the recon report as a guide, define each wizard step as a `TestGoal` with specific values. The executor runs them in sequence, passing the result of each step forward as context for the next:

```csharp
var wizardRun = new WizardRun
{
    Name          = "Registration — Happy Path",
    BaseUrl       = "https://your-app.com",
    StopOnFailure = true,
    LoginCredentials = new LoginCredentials { Username = "test@example.com", Password = "password" },
    Steps = new List<WizardStep>
    {
        new WizardStep
        {
            StepNumber = 1,
            Goal = new TestGoal
            {
                Scenario   = "Select test type on step 1",
                Objectives = new[] { "Select 'SAT' from the test type dropdown", "Click Next" },
                Context    = new Dictionary<string, object> { ["StepNumber"] = 1 }
            }
        }
        // ... add a step per wizard page
    }
};

var executor = new WizardExecutor(agenticExecutor, driver);
var result   = await executor.RunAsync(wizardRun);
```

---

### Step 8 — AI Visual Regression Testing

Traditional visual testing tools like Applitools are expensive and require separate infrastructure. This framework builds lightweight AI-powered visual regression directly into your test suite.

**Phase 1 — Capture Baseline** (`CaptureBaseline_SauceDemoCheckout`)

Run once to establish the known-good reference. The agent navigates each page and saves a screenshot per navigation:

```
VisualTesting/SauceDemo/Baseline/
├── 01_login.png
├── 02_inventory.png
├── 03_cart.png
├── 04_checkoutinfo.png
├── 05_checkoutsummary.png
└── 06_orderconfirmation.png
```

**Phase 2 — Execute & Analyse** (`ExecuteAndAnalyse_SauceDemoCheckout`)

Run against any build. The agent captures the same pages, sends each baseline/execution pair to the AI vision model, and gets back structured findings:

```csharp
await agent.CaptureAndAnalyseAsync("02_Inventory");
```

The AI reports on four categories for every page:
- **Layout** — shifts, misaligned elements, broken styling
- **Missing/Unexpected Elements** — buttons, content, or sections that appeared or disappeared
- **Error Messages** — any visible errors or warnings on the page
- **Accessibility Issues** — contrast, missing labels, structural problems

Each finding includes a severity (Critical / High / Medium / Low) and a confidence score. Results are compiled into a self-contained HTML report at `VisualTesting/SauceDemo/visual_report.html` showing baseline and execution screenshots side by side.

---

### Step 9 — Push Results Directly to Zephyr Scale via API

Rather than importing a CSV manually, the framework can create a test cycle, link all generated test cases, and post execution results directly to Zephyr Scale through the REST API — closing the full loop end to end.

```csharp
var client  = new ZephyrApiClient();
var manager = new ZephyrCycleManager(client);
var cycle   = await manager.CreateCycleFromTestCasesAsync("Sprint 42 — Login Feature", testCases);

// Map directly from AgenticResult
await manager.UpdateFromAgenticResultAsync(cycle, agenticResult);

// Or update individual results manually
await manager.UpdateExecutionResultsAsync(cycle, new Dictionary<string, string>
{
    ["User can login with valid credentials"] = "Pass",
    ["User sees error with invalid password"] = "Fail"
});
```

Requires three additional environment variables in `tests.runsettings`:

```xml
<ZEPHYR_BASE_URL>https://api.zephyrscale.smartbear.com/v2</ZEPHYR_BASE_URL>
<ZEPHYR_PROJECT_KEY>PROJ</ZEPHYR_PROJECT_KEY>
<ZEPHYR_API_TOKEN>your-zephyr-token</ZEPHYR_API_TOKEN>
```

---

## 🗺️ The Full Picture

```
┌─────────────────────┐
│  Jira Story (API)   │──┐
├─────────────────────┤  │                           ┌──────────────────────┐
│  Manual Story Text  │──┼──► TestScaffoldGenerator ─► Zephyr CSV Import    │
├─────────────────────┤  │        (AI Agent)         ├──────────────────────┤
│  Live URL Analysis  │──┘                           │ TestGoal Stubs (.cs) │
└─────────────────────┘                              ├──────────────────────┤
                                                     │ Zephyr API Cycle     │
┌─────────────────────┐                              │ + Execution Results  │
│  Wizard Recon       │──► HTML Report               └──────────────────────┘
│  (screenshots +     │    + Field Metadata
│   field metadata)   │──► Visual Baseline
└─────────────────────┘         │
                                ▼
┌─────────────────────┐   ┌──────────────────────┐
│  Wizard Executor    │   │ AI Visual Regression  │
│  (TestGoal per step)│   │ Baseline vs Execution │
│  + context chaining │   │ HTML Report + Findings│
└─────────────────────┘   └──────────────────────┘
```

---

## 🎯 Why This Matters

The QA industry is shifting. Static, selector-based automation breaks constantly and doesn't scale. Agentic frameworks that understand *intent* rather than *implementation* are the future of quality engineering.

This project demonstrates:
- Applied AI in a real QA engineering context
- End-to-end integration across Jira, Zephyr, and NUnit
- Practical use of Semantic Kernel for agentic workflows
- A scalable approach to test design that eliminates manual boilerplate

---

## 📫 Connect

**Daniel** — Principal SDET | AI Quality Engineering  
[![LinkedIn](https://img.shields.io/badge/LinkedIn-Connect-blue?logo=linkedin)](https://www.linkedin.com/in/YOUR_LINKEDIN)
[![GitHub](https://img.shields.io/badge/GitHub-Follow-black?logo=github)](https://github.com/YOUR_USERNAME)

---

## 📄 License

MIT License — free to use, adapt, and build upon.
