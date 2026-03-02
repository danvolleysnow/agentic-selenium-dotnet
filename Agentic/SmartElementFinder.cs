using OpenQA.Selenium;
using System;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;

namespace SeleniumTestProject.Agentic
{
    public class SmartElementFinder
    {
        private readonly IWebDriver driver;

        public SmartElementFinder(IWebDriver driver)
        {
            this.driver = driver;
        }

        // Find elements by semantic meaning, not hardcoded selectors
        public IWebElement? FindByPurpose(string purpose)
        {
            Console.WriteLine($"    [AI] Searching for element with purpose: {purpose}");

            // Strategy 1: Look for text content
            if (purpose.Contains("title", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("headline", StringComparison.OrdinalIgnoreCase))
            {
                var candidates = driver.FindElements(By.TagName("a"))
                    .Where(e => e.Text.Length > 10 && e.Text.Length < 200)
                    .Where(e => e.GetCssValue("font-size").Contains("14") ||
                               e.GetCssValue("font-weight").Contains("bold"))
                    .ToList();

                if (candidates.Any())
                {
                    Console.WriteLine($"    [AI] Found {candidates.Count} title candidates, selecting first");
                    return candidates.First();
                }
            }

            // Strategy 2: Look for vote/score elements
            if (purpose.Contains("score", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("vote", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("points", StringComparison.OrdinalIgnoreCase))
            {
                var candidates = driver.FindElements(By.TagName("span"))
                    .Where(e => Regex.IsMatch(e.Text, @"\d+\s*(point|vote|score)", RegexOptions.IgnoreCase))
                    .ToList();

                if (candidates.Any())
                {
                    Console.WriteLine($"    [AI] Found {candidates.Count} score elements");
                    return candidates.First();
                }
            }

            // Strategy 3: Look for metadata (author, time, etc)
            if (purpose.Contains("author", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("user", StringComparison.OrdinalIgnoreCase))
            {
                var candidates = driver.FindElements(By.TagName("a"))
                    .Where(e => e.GetAttribute("href")?.Contains("user") == true)
                    .ToList();

                if (candidates.Any())
                {
                    Console.WriteLine($"    [AI] Found {candidates.Count} author links");
                    return candidates.First();
                }
            }

            Console.WriteLine($"    [AI] Could not find element for purpose: {purpose}");
            return null;
        }

        public List<IWebElement> FindAllByPurpose(string purpose, int maxResults = 10)
        {
            Console.WriteLine($"    [AI] Searching for multiple elements: {purpose}");

            // Find article/story containers
            if (purpose.Contains("article", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("story", StringComparison.OrdinalIgnoreCase) ||
                purpose.Contains("post", StringComparison.OrdinalIgnoreCase))
            {
                // Look for repeating structures
                var candidates = driver.FindElements(By.ClassName("athing"))
                    .Take(maxResults)
                    .ToList();

                if (candidates.Any())
                {
                    Console.WriteLine($"    [AI] Found {candidates.Count} article elements");
                    return candidates;
                }
            }

            return new List<IWebElement>();
        }

        public string ExtractTextSafely(IWebElement element)
        {
            try
            {
                return element.Text;
            }
            catch
            {
                return "[Could not extract text]";
            }
        }
    }
}