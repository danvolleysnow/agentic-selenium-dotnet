using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenQA.Selenium;

namespace SeleniumTestProject.Agentic
{
    public class AgenticPomGenerator
    {
        private readonly IWebDriver driver;

        public AgenticPomGenerator(IWebDriver driver)
        {
            this.driver = driver;
        }

        public string GeneratePageObjectClass(string pageName, string url)
        {
            Console.WriteLine($"[AI] Analyzing page: {url}");
            driver.Navigate().GoToUrl(url);

            var discoveredElements = DiscoverPageElements();

            return BuildPageObjectClass(pageName, discoveredElements);
        }

        private List<DiscoveredElement> DiscoverPageElements()
        {
            var elements = new List<DiscoveredElement>();

            // Find all buttons
            var buttons = driver.FindElements(By.TagName("button"));
            foreach (var btn in buttons.Take(20)) // Limit to avoid overwhelming
            {
                var selector = GenerateSelector(btn);
                if (!string.IsNullOrEmpty(selector))
                {
                    elements.Add(new DiscoveredElement
                    {
                        Name = SanitizeName(btn.Text) + "Button",
                        Type = "IWebElement",
                        Selector = selector,
                        How = "CssSelector"
                    });
                }
            }

            // Find all input fields
            var inputs = driver.FindElements(By.TagName("input"));
            foreach (var input in inputs.Take(20))
            {
                var selector = GenerateSelector(input);
                var inputType = input.GetAttribute("type") ?? "text";

                if (!string.IsNullOrEmpty(selector))
                {
                    elements.Add(new DiscoveredElement
                    {
                        Name = SanitizeName(input.GetAttribute("name") ?? input.GetAttribute("id") ?? inputType) + "Field",
                        Type = "IWebElement",
                        Selector = selector,
                        How = "CssSelector"
                    });
                }
            }

            // Find all links
            var links = driver.FindElements(By.TagName("a"));
            foreach (var link in links.Take(20))
            {
                var selector = GenerateSelector(link);
                if (!string.IsNullOrEmpty(selector) && !string.IsNullOrWhiteSpace(link.Text))
                {
                    elements.Add(new DiscoveredElement
                    {
                        Name = SanitizeName(link.Text) + "Link",
                        Type = "IWebElement",
                        Selector = selector,
                        How = "CssSelector"
                    });
                }
            }

            Console.WriteLine($"[AI] Discovered {elements.Count} elements");
            return elements;
        }

        private string GenerateSelector(IWebElement element)
        {
            // Priority order: ID > Name > Class > XPath

            var id = element.GetAttribute("id");
            if (!string.IsNullOrEmpty(id))
                return $"#{id}";

            var name = element.GetAttribute("name");
            if (!string.IsNullOrEmpty(name))
                return $"[name='{name}']";

            var className = element.GetAttribute("class");
            if (!string.IsNullOrEmpty(className))
            {
                var firstClass = className.Split(' ').FirstOrDefault();
                if (!string.IsNullOrEmpty(firstClass))
                    return $".{firstClass}";
            }

            // Fallback to tag name (not ideal but works)
            return element.TagName;
        }

        private string SanitizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Unknown";

            // Remove special chars, convert to PascalCase
            name = new string(name.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray());
            name = string.Join("", name.Split(' ').Select(w =>
                char.ToUpper(w[0]) + w.Substring(1).ToLower()));

            return name;
        }

        private string BuildPageObjectClass(string pageName, List<DiscoveredElement> elements)
        {
            var sb = new StringBuilder();

            sb.AppendLine("using OpenQA.Selenium;");
            sb.AppendLine("using SeleniumExtras.PageObjects;");
            sb.AppendLine();
            sb.AppendLine($"namespace GeneratedPageObjects");
            sb.AppendLine("{");
            sb.AppendLine($"    public class {pageName}Page");
            sb.AppendLine("    {");
            sb.AppendLine("        private readonly IWebDriver driver;");
            sb.AppendLine();
            sb.AppendLine($"        public {pageName}Page(IWebDriver driver)");
            sb.AppendLine("        {");
            sb.AppendLine("            this.driver = driver;");
            sb.AppendLine("            PageFactory.InitElements(driver, this);");
            sb.AppendLine("        }");
            sb.AppendLine();

            // Add discovered elements with = default!
            foreach (var elem in elements)
            {
                sb.AppendLine($"        [FindsBy(How = How.CssSelector, Using = \"{elem.Selector}\")]");
                sb.AppendLine($"        public {elem.Type} {elem.Name} {{ get; set; }} = default!;");  // ← Added = default!
                sb.AppendLine();
            }

            sb.AppendLine("    }");
            sb.AppendLine("}");

            return sb.ToString();
        }

        public class DiscoveredElement
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public string Selector { get; set; } = string.Empty;
            public string How { get; set; } = string.Empty;
        }
    }
}