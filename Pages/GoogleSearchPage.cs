using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using System;

namespace GoogleSearchPage
{
    /// <summary>
    /// Page Object Model for Google Search page.
    /// Encapsulates all interactions with the Google search page elements.
    /// </summary>
    public class GoogleSearchPage
    {
        private readonly IWebDriver _driver;
        private readonly WebDriverWait _wait;

        // Element locators
        private readonly By SearchInputLocator = By.Name("q");
        private readonly By SearchButtonLocator = By.Name("btnK");
        private readonly By ResultsLocator = By.CssSelector("div.g");

        public GoogleSearchPage(IWebDriver driver)
        {
            _driver = driver;
            _wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
        }

        /// <summary>
        /// Navigate to Google homepage.
        /// </summary>
        public void Navigate()
        {
            _driver.Navigate().GoToUrl("https://www.google.com");
        }

        /// <summary>
        /// Perform a search with the given query.
        /// </summary>
        /// <param name="searchQuery">The search term to look for</param>
        public void SearchFor(string searchQuery)
        {
            var searchInput = _wait.Until(d => d.FindElement(SearchInputLocator));
            searchInput.Clear();
            searchInput.SendKeys(searchQuery);
            searchInput.Submit();
        }

        /// <summary>
        /// Wait for search results to load and get the count.
        /// </summary>
        /// <returns>Number of search results</returns>
        public int GetResultCount()
        {
            _wait.Until(d => d.FindElements(ResultsLocator).Count > 0);
            return _driver.FindElements(ResultsLocator).Count;
        }

        /// <summary>
        /// Get the page title.
        /// </summary>
        /// <returns>The current page title</returns>
        public string GetPageTitle()
        {
            return _driver.Title;
        }
    }
}
