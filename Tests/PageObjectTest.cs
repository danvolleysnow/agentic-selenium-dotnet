using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using System;
using System.IO;
using SeleniumTestProject.Agentic;

namespace SeleniumTestProject.Tests
{
    [TestFixture]
    [Category("Utility")]
    [Category("DoNotRun")]  // Double insurance
    public class PageObjectTest
    {
        private IWebDriver driver = null!;

        [SetUp]
        public void Setup()
        {
            driver = new ChromeDriver();
        }

        [TearDown]
        public void TearDown()
        {
            driver?.Quit();
        }

        // Opens a browser — navigate to any page within 60 seconds.
        // Discovers buttons, inputs, and links, then writes a POM class file.
        [Test]
        [Explicit]
        public void GeneratePOMClassFromUrl()
        {
            driver.Navigate().GoToUrl("about:blank");
            Console.WriteLine("Browser open. Navigate to the page you want to generate a POM for. Waiting up to 60 seconds...");

            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (DateTime.UtcNow < deadline)
            {
                string current = driver.Url;
                if (!string.IsNullOrEmpty(current) && current != "about:blank" && current != "data:,")
                {
                    System.Threading.Thread.Sleep(2000); // let the page finish loading
                    break;
                }
                System.Threading.Thread.Sleep(500);
            }

            string url = driver.Url;
            if (url == "about:blank" || url == "data:,")
            {
                Assert.Fail("No URL navigated to within 60 seconds.");
                return;
            }

            // Derive a page name from the last path segment of the URL, e.g. "saucedemo.com" → "Saucedemo"
            string host = new Uri(url).Host.Split('.')[0];
            string pageName = char.ToUpper(host[0]) + host[1..];

            var generator = new AgenticPomGenerator(driver);
            string pomClass = generator.GeneratePageObjectClass(pageName, url);

            string filename = $"Generated_{pageName}Page.cs";
            File.WriteAllText(filename, pomClass);

            Console.WriteLine($"✓ Generated: {filename}");
        }
    }
}

