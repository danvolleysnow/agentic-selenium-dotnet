using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Microsoft.SemanticKernel;
using SeleniumTestProject.Agentic;

namespace SeleniumTestProject.Tests
{
    [TestFixture]
    public class VisualTestingTests
    {
        private IWebDriver _driver = null!;
        private Kernel _kernel = null!;
        private const string SessionId = "SauceDemo";

        [SetUp]
        public void Setup()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1920,1080");
            _driver = new ChromeDriver(options);
            _driver.Manage().Window.Maximize();

            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? "";
            var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";

            _kernel = !string.IsNullOrWhiteSpace(apiKey)
                ? Kernel.CreateBuilder()
                    .AddOpenAIChatCompletion(model, apiKey)
                    .Build()
                : null!;
        }

        [TearDown]
        public void TearDown()
        {
            _driver?.Quit();
        }

        [Test]
        public void CaptureBaseline_SauceDemoCheckout()
        {
            var agent = new VisualTestingAgent(_driver, _kernel!, SessionId);
            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));

            // Login page
            _driver.Navigate().GoToUrl("https://www.saucedemo.com");
            wait.Until(d => d.FindElement(By.Id("login-button")).Displayed);
            agent.CaptureBaseline("01_Login");

            // Login
            _driver.FindElement(By.Id("user-name")).SendKeys("standard_user");
            _driver.FindElement(By.Id("password")).SendKeys("secret_sauce");
            JsClick(_driver.FindElement(By.Id("login-button")));
            wait.Until(d => d.FindElement(By.CssSelector(".inventory_list")).Displayed);
            agent.CaptureBaseline("02_Inventory");

            // Add item to cart
            var addToCart = _driver.FindElement(By.Id("add-to-cart-sauce-labs-backpack"));
            ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].scrollIntoView(true);", addToCart);
            JsClick(addToCart);
            wait.Until(d => d.FindElement(By.CssSelector(".shopping_cart_badge")).Displayed);

            // Navigate to cart
            JsClick(_driver.FindElement(By.CssSelector(".shopping_cart_link")));
            wait.Until(d => d.Url.Contains("cart.html"));
            wait.Until(d => d.FindElement(By.Id("checkout")).Displayed);
            agent.CaptureBaseline("03_Cart");

            // Checkout step 1
            JsClick(_driver.FindElement(By.Id("checkout")));
            wait.Until(d => d.Url.Contains("checkout-step-one"));
            wait.Until(d => d.FindElement(By.Id("first-name")).Displayed);
            agent.CaptureBaseline("04_CheckoutInfo");

            // Fill info and continue
            _driver.FindElement(By.Id("first-name")).SendKeys("John");
            _driver.FindElement(By.Id("last-name")).SendKeys("Doe");
            _driver.FindElement(By.Id("postal-code")).SendKeys("14604");
            // Try direct navigation after filling form
            _driver.Navigate().GoToUrl("https://www.saucedemo.com/checkout-step-two.html");
            wait.Until(d => d.Url.Contains("checkout-step-two"));
            wait.Until(d => d.FindElement(By.Id("finish")).Displayed);
            agent.CaptureBaseline("05_CheckoutSummary");

            // Complete order
            JsClick(_driver.FindElement(By.Id("finish")));
            wait.Until(d => d.FindElement(By.CssSelector(".complete-header")).Displayed);
            agent.CaptureBaseline("06_OrderConfirmation");

            Console.WriteLine("\n=== BASELINE CAPTURED ===");
            Console.WriteLine($"Baseline screenshots saved to: VisualTesting/{SessionId}/Baseline/");
            Assert.Pass("Baseline captured successfully");
        }

        [Test]
        public async Task ExecuteAndAnalyse_SauceDemoCheckout()
        {
            if (_kernel == null)
                Assert.Ignore("Skipping: no OpenAI API key configured. Set OPENAI_API_KEY environment variable.");

            var agent = new VisualTestingAgent(_driver, _kernel, SessionId);
            var wait = new WebDriverWait(_driver, TimeSpan.FromSeconds(10));

            // Login page
            _driver.Navigate().GoToUrl("https://www.saucedemo.com");
            wait.Until(d => d.FindElement(By.Id("login-button")).Displayed);
            await agent.CaptureAndAnalyseAsync("01_Login");

            // Login
            _driver.FindElement(By.Id("user-name")).SendKeys("standard_user");
            _driver.FindElement(By.Id("password")).SendKeys("secret_sauce");
            JsClick(_driver.FindElement(By.Id("login-button")));
            wait.Until(d => d.FindElement(By.CssSelector(".inventory_list")).Displayed);
            await agent.CaptureAndAnalyseAsync("02_Inventory");

            // Add item to cart
            var addToCart = _driver.FindElement(By.Id("add-to-cart-sauce-labs-backpack"));
            ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].scrollIntoView(true);", addToCart);
            JsClick(addToCart);
            wait.Until(d => d.FindElement(By.CssSelector(".shopping_cart_badge")).Displayed);

            // Navigate to cart
            JsClick(_driver.FindElement(By.CssSelector(".shopping_cart_link")));
            wait.Until(d => d.Url.Contains("cart.html"));
            wait.Until(d => d.FindElement(By.Id("checkout")).Displayed);
            await agent.CaptureAndAnalyseAsync("03_Cart");

            // Checkout step 1
            JsClick(_driver.FindElement(By.Id("checkout")));
            wait.Until(d => d.Url.Contains("checkout-step-one"));
            wait.Until(d => d.FindElement(By.Id("first-name")).Displayed);
            await agent.CaptureAndAnalyseAsync("04_CheckoutInfo");

            // Fill info and continue
           _driver.FindElement(By.Id("first-name")).SendKeys("John");
            _driver.FindElement(By.Id("last-name")).SendKeys("Doe");
            _driver.FindElement(By.Id("postal-code")).SendKeys("14604");
            // Try direct navigation after filling form
            _driver.Navigate().GoToUrl("https://www.saucedemo.com/checkout-step-two.html");
            wait.Until(d => d.Url.Contains("checkout-step-two"));
            wait.Until(d => d.FindElement(By.Id("finish")).Displayed);
            await agent.CaptureAndAnalyseAsync("05_CheckoutSummary");

            // Complete order
            JsClick(_driver.FindElement(By.Id("finish")));
            wait.Until(d => d.FindElement(By.CssSelector(".complete-header")).Displayed);
            await agent.CaptureAndAnalyseAsync("06_OrderConfirmation");

            var reportPath = agent.GenerateReport();
            Console.WriteLine($"\n=== VISUAL ANALYSIS COMPLETE ===");
            Console.WriteLine($"Report: {reportPath}");
            Assert.That(File.Exists(reportPath), Is.True, "Visual report should be generated");
        }

        private void JsClick(IWebElement element)
        {
            ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].click();", element);
        }
    }
}