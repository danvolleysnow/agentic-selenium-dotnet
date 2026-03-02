using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using SeleniumTestProject.Agentic;

namespace SeleniumTestProject.Tests
{
    /// <summary>
    /// Demonstrates the two-phase wizard testing workflow:
    ///
    ///   Phase 1 — Recon: WizardReconAgent navigates the wizard with random data,
    ///             capturing screenshots and field metadata for every step.
    ///             Output: WizardRecon/wizard_summary.html + per-step JSON + screenshots
    ///
    ///   Phase 2 — Execute: WizardExecutor runs a targeted scenario using specific
    ///             TestGoal definitions per step, built from the recon output.
    ///
    /// Typical workflow:
    ///   1. Run ReconWizard_SauceDemo to map the wizard
    ///   2. Open WizardRecon/wizard_summary.html to review all fields and options
    ///   3. Update ExecuteWizard_SauceDemo with specific values for your test scenario
    ///   4. Run ExecuteWizard_SauceDemo for a repeatable targeted test
    /// </summary>
    [TestFixture]
    public class WizardTests
    {
        private IWebDriver _driver = null!;
        private AgenticExecutor _agenticExecutor = null!;

        [SetUp]
        public void Setup()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1920,1080");
            _driver = new ChromeDriver(options);
            _driver.Manage().Window.Maximize();

            _agenticExecutor = new AgenticExecutor(_driver, "mock-token-for-demo");
        }

        [TearDown]
        public void TearDown()
        {
            _driver?.Quit();
        }

        /// <summary>
        /// Phase 1 — Recon run against SauceDemo.
        /// Navigates the full flow with random data, capturing screenshots and
        /// field metadata for every step. Review the HTML report to plan targeted tests.
        /// </summary>
        [Test]
        [Category("Recon")]
        public async Task ReconWizard_SauceDemo()
        {
            var config = new WizardConfig
            {
                BaseUrl = "https://www.saucedemo.com",
                WizardStartUrl = "https://www.saucedemo.com",
                LoginCredentials = new LoginCredentials
                {
                    Username = "standard_user",
                    Password = "secret_sauce"
                },
                UseRandomData = true,
                PaymentCard = "4111111111111111",
                MaxSteps = 10,
                NavigationSteps = new Dictionary<string, string>
                {
                    // Inventory page — add first product to cart, then click cart icon
                    ["inventory"] = ".btn_add_to_cart_container button | .shopping_cart_link",
                    // Cart page — click Checkout button
                    ["cart"] = "#checkout",
                    // Checkout info page — fill fields then click Continue
                    ["checkout-step-one"] = "#first-name | #last-name | #postal-code | #continue",
                    // Checkout summary — click Finish
                    ["checkout-step-two"] = "#finish"
                }
            };

            var recon = new WizardReconAgent(_driver, outputDirectory: "WizardRecon/SauceDemo");
            var result = await recon.RunAsync(config);

            Console.WriteLine($"\n=== RECON COMPLETE ===");
            Console.WriteLine($"Steps captured: {result.Steps.Count}");
            Console.WriteLine($"HTML Report: {result.HtmlReportPath}");

            foreach (var step in result.Steps)
            {
                Console.WriteLine($"\n  Step {step.StepNumber}: {step.Title}");
                foreach (var field in step.Fields)
                {
                    var opts = field.Options.Count > 0 ? $" [{string.Join(", ", field.Options)}]" : "";
                    Console.WriteLine($"    • [{field.Type}] {field.Label}{(field.IsRequired ? "*" : "")}{opts}");
                }
            }

            Assert.That(result.Steps, Is.Not.Empty, "Should capture at least one step");
            Assert.That(File.Exists(result.HtmlReportPath), Is.True, "HTML report should be generated");
        }

        /// <summary>
        /// Phase 1 — Recon run against a custom URL.
        /// Update BaseUrl, WizardStartUrl, and LoginCredentials for your application.
        /// </summary>
        [Test]
        [Category("Recon")]
        [Explicit("Update config with your application URL and credentials before running")]
        public async Task ReconWizard_Custom()
        {
            var config = new WizardConfig
            {
                // ── Update these for your application ──────────────────────────
                BaseUrl = "https://your-app.com",
                WizardStartUrl = "https://your-app.com/register",
                LoginCredentials = new LoginCredentials
                {
                    Username = "your-test-user@example.com",
                    Password = "your-test-password"
                },
                // ──────────────────────────────────────────────────────────────
                UseRandomData = true,
                PaymentCard = "4111111111111111",
                MaxSteps = 20
            };

            var recon = new WizardReconAgent(_driver, outputDirectory: "WizardRecon/Custom");
            var result = await recon.RunAsync(config);

            Console.WriteLine($"\n=== RECON COMPLETE ===");
            Console.WriteLine($"Steps captured : {result.Steps.Count}");
            Console.WriteLine($"HTML Report    : {result.HtmlReportPath}");

            Assert.That(result.Steps, Is.Not.Empty, "Should capture at least one step");
            Assert.That(File.Exists(result.HtmlReportPath), Is.True, "HTML report should be generated");
        }

        /// <summary>
        /// Phase 2 — Targeted execution against SauceDemo checkout wizard.
        /// Each step is defined as a TestGoal with specific objectives.
        /// Build this from the recon output — update values to match your scenario.
        /// </summary>
        [Test]
        [Category("Integration")]
        [Explicit("Integration test — run ReconWizard_SauceDemo first to verify step structure")]
        public async Task ExecuteWizard_SauceDemo_Checkout()
        {
            var wizardRun = new WizardRun
            {
                Name = "SauceDemo — Standard Checkout Flow",
                BaseUrl = "https://www.saucedemo.com",
                WizardStartUrl = "https://www.saucedemo.com",
                StopOnFailure = true,
                LoginCredentials = new LoginCredentials
                {
                    Username = "standard_user",
                    Password = "secret_sauce"
                },
                Steps = new List<WizardStep>
                {
                    new WizardStep
                    {
                        StepNumber = 1,
                        Goal = new TestGoal
                        {
                            Scenario   = "Add a product to cart from the inventory page",
                            Objectives = new[]
                            {
                                "Verify the inventory page has loaded with products",
                                "Click 'Add to cart' on the first available product",
                                "Verify the cart badge updates to show 1 item",
                                "Click the cart icon to navigate to the cart"
                            },
                            Context = new Dictionary<string, object>
                            {
                                ["BaseUrl"]     = "https://www.saucedemo.com/inventory.html",
                                ["StepNumber"]  = 1,
                                ["TotalSteps"]  = 3
                            }
                        }
                    },
                    new WizardStep
                    {
                        StepNumber = 2,
                        Goal = new TestGoal
                        {
                            Scenario   = "Proceed through checkout step 1 — customer information",
                            Objectives = new[]
                            {
                                "Click the Checkout button on the cart page",
                                "Enter first name 'John'",
                                "Enter last name 'Doe'",
                                "Enter zip code '14604'",
                                "Click Continue and verify the order summary page loads"
                            },
                            Context = new Dictionary<string, object>
                            {
                                ["BaseUrl"]     = "https://www.saucedemo.com/cart.html",
                                ["StepNumber"]  = 2,
                                ["TotalSteps"]  = 3,
                                ["FirstName"]   = "John",
                                ["LastName"]    = "Doe",
                                ["ZipCode"]     = "14604"
                            }
                        }
                    },
                    new WizardStep
                    {
                        StepNumber = 3,
                        Goal = new TestGoal
                        {
                            Scenario   = "Review order summary and complete checkout",
                            Objectives = new[]
                            {
                                "Verify the order summary shows the correct item",
                                "Verify the total price is displayed",
                                "Click Finish to complete the order",
                                "Verify the order confirmation page is displayed"
                            },
                            Context = new Dictionary<string, object>
                            {
                                ["BaseUrl"]    = "https://www.saucedemo.com/checkout-step-two.html",
                                ["StepNumber"] = 3,
                                ["TotalSteps"] = 3
                            }
                        }
                    }
                }
            };

            var executor = new WizardExecutor(_agenticExecutor, _driver);
            var result = await executor.RunAsync(wizardRun);

            Console.WriteLine($"\n=== WIZARD EXECUTION COMPLETE ===");
            Console.WriteLine($"Overall: {(result.Success ? "✓ PASSED" : "✗ FAILED")}");
            foreach (var step in result.StepResults)
                Console.WriteLine($"  Step {step.StepNumber} ({step.StepName}): {(step.Success ? "✓" : "✗")} {step.FailureReason}");

            Assert.That(result.Success, Is.True,
                $"Wizard execution failed at step: {result.StepResults.Find(s => !s.Success)?.StepName}");
        }
    }
}