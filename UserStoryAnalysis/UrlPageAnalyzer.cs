using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

namespace SeleniumTestProject.TestCaseGeneration
{
    /// <summary>
    /// Uses Selenium to analyse a live URL and extract page structure —
    /// forms, inputs, navigation, buttons, CTAs, and page sections —
    /// into a structured summary suitable for AI-driven test case generation.
    /// </summary>
    public class UrlPageAnalyzer
    {
        private readonly IWebDriver _driver;
        private readonly bool _ownsDriver;

        /// <summary>
        /// Use this constructor to provide an existing WebDriver instance (e.g. from a test).
        /// </summary>
        public UrlPageAnalyzer(IWebDriver driver)
        {
            _driver    = driver;
            _ownsDriver = false;
        }

        /// <summary>
        /// Use this constructor to create a standalone headless ChromeDriver internally.
        /// The driver will be disposed when DisposeDriver() is called.
        /// </summary>
        public UrlPageAnalyzer()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1920,1080");
            _driver     = new ChromeDriver(options);
            _ownsDriver = true;
        }

        /// <summary>
        /// Navigates to the given URL and returns a PageAnalysis containing all
        /// discovered elements and a plain-text summary for use in AI prompts.
        /// </summary>
        public PageAnalysis Analyse(string url)
        {
            Console.WriteLine($"[UrlPageAnalyzer] Navigating to: {url}");
            _driver.Navigate().GoToUrl(url);

            // Allow dynamic content to settle
            System.Threading.Thread.Sleep(2000);

            var analysis = new PageAnalysis
            {
                Url       = url,
                PageTitle = _driver.Title
            };

            analysis.Forms          = ExtractForms();
            analysis.Inputs         = ExtractInputs();
            analysis.Buttons        = ExtractButtons();
            analysis.NavigationLinks = ExtractNavigation();
            analysis.PageSections   = ExtractSections();
            analysis.Summary        = BuildSummary(analysis);

            Console.WriteLine($"[UrlPageAnalyzer] Analysis complete — " +
                $"{analysis.Forms.Count} form(s), " +
                $"{analysis.Inputs.Count} input(s), " +
                $"{analysis.Buttons.Count} button(s), " +
                $"{analysis.NavigationLinks.Count} nav link(s), " +
                $"{analysis.PageSections.Count} section(s)");

            return analysis;
        }

        private List<FormInfo> ExtractForms()
        {
            var forms  = new List<FormInfo>();
            var formEls = _driver.FindElements(By.TagName("form"));

            foreach (var form in formEls)
            {
                try
                {
                    var inputs = form.FindElements(By.CssSelector("input, select, textarea"))
                        .Select(i => new InputInfo
                        {
                            Type        = GetAttr(i, "type") ?? i.TagName,
                            Name        = GetAttr(i, "name") ?? GetAttr(i, "id") ?? "",
                            Placeholder = GetAttr(i, "placeholder") ?? "",
                            IsRequired  = i.GetAttribute("required") != null
                        })
                        .Where(i => i.Type != "hidden")
                        .ToList();

                    forms.Add(new FormInfo
                    {
                        Action  = GetAttr(form, "action") ?? "",
                        Method  = GetAttr(form, "method") ?? "GET",
                        Inputs  = inputs
                    });
                }
                catch { /* skip unreadable forms */ }
            }
            return forms;
        }

        private List<InputInfo> ExtractInputs()
        {
            return _driver.FindElements(By.CssSelector("input:not([type='hidden']), select, textarea"))
                .Select(i =>
                {
                    try
                    {
                        return new InputInfo
                        {
                            Type        = GetAttr(i, "type") ?? i.TagName,
                            Name        = GetAttr(i, "name") ?? GetAttr(i, "id") ?? GetAttr(i, "aria-label") ?? "",
                            Placeholder = GetAttr(i, "placeholder") ?? "",
                            IsRequired  = i.GetAttribute("required") != null
                        };
                    }
                    catch { return null; }
                })
                .Where(i => i != null && !string.IsNullOrWhiteSpace(i.Name))
                .Select(i => i!)
                .DistinctBy(i => i.Name)
                .Take(30)
                .ToList();
        }

        private List<ButtonInfo> ExtractButtons()
        {
            return _driver.FindElements(By.CssSelector("button, input[type='submit'], input[type='button'], a[role='button'], [role='button']"))
                .Select(b =>
                {
                    try
                    {
                        return new ButtonInfo
                        {
                            Text    = b.Text?.Trim() ?? GetAttr(b, "value") ?? GetAttr(b, "aria-label") ?? "",
                            Type    = GetAttr(b, "type") ?? "button",
                            Href    = GetAttr(b, "href") ?? ""
                        };
                    }
                    catch { return null; }
                })
                .Where(b => b != null && !string.IsNullOrWhiteSpace(b.Text))
                .Select(b => b!)
                .DistinctBy(b => b.Text)
                .Take(20)
                .ToList();
        }

        private List<NavLinkInfo> ExtractNavigation()
        {
            var navSelectors = new[] { "nav a", "header a", "[role='navigation'] a", ".nav a", ".navbar a", ".menu a" };

            foreach (var selector in navSelectors)
            {
                var links = _driver.FindElements(By.CssSelector(selector))
                    .Select(a =>
                    {
                        try
                        {
                            return new NavLinkInfo
                            {
                                Text = a.Text?.Trim() ?? "",
                                Href = GetAttr(a, "href") ?? ""
                            };
                        }
                        catch { return null; }
                    })
                    .Where(l => l != null && !string.IsNullOrWhiteSpace(l.Text))
                    .Select(l => l!)
                    .DistinctBy(l => l.Text)
                    .Take(15)
                    .ToList();

                if (links.Count > 0) return links;
            }
            return new List<NavLinkInfo>();
        }

        private List<string> ExtractSections()
        {
            var sections = new List<string>();

            // Page headings give a good overview of content sections
            var headings = _driver.FindElements(By.CssSelector("h1, h2, h3"))
                .Select(h => { try { return h.Text?.Trim(); } catch { return null; } })
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct()
                .Take(15)
                .ToList();

            sections.AddRange(headings!);

            // Also check for landmark regions
            var landmarks = _driver.FindElements(By.CssSelector("main, section[aria-label], aside, footer"))
                .Select(el =>
                {
                    try
                    {
                        var label = GetAttr(el, "aria-label") ?? el.TagName;
                        return !string.IsNullOrWhiteSpace(label) ? label : null;
                    }
                    catch { return null; }
                })
                .Where(l => l != null)
                .Select(l => l!)
                .Take(10)
                .ToList();

            sections.AddRange(landmarks);
            return sections.Distinct().ToList();
        }

        private string BuildSummary(PageAnalysis analysis)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Page: {analysis.PageTitle}");
            sb.AppendLine($"URL: {analysis.Url}");
            sb.AppendLine();

            if (analysis.PageSections.Any())
            {
                sb.AppendLine("## Page Sections / Headings");
                foreach (var s in analysis.PageSections)
                    sb.AppendLine($"  - {s}");
                sb.AppendLine();
            }

            if (analysis.NavigationLinks.Any())
            {
                sb.AppendLine("## Navigation Links");
                foreach (var l in analysis.NavigationLinks)
                    sb.AppendLine($"  - {l.Text} ({l.Href})");
                sb.AppendLine();
            }

            if (analysis.Forms.Any())
            {
                sb.AppendLine("## Forms");
                foreach (var f in analysis.Forms)
                {
                    sb.AppendLine($"  Form (method={f.Method}, action={f.Action}):");
                    foreach (var i in f.Inputs)
                        sb.AppendLine($"    - {i.Type}: {i.Name} {(i.IsRequired ? "[required]" : "")} {(string.IsNullOrWhiteSpace(i.Placeholder) ? "" : $"placeholder='{i.Placeholder}'")}");
                }
                sb.AppendLine();
            }

            if (analysis.Inputs.Any())
            {
                sb.AppendLine("## Standalone Inputs");
                foreach (var i in analysis.Inputs)
                    sb.AppendLine($"  - {i.Type}: {i.Name} {(i.IsRequired ? "[required]" : "")}");
                sb.AppendLine();
            }

            if (analysis.Buttons.Any())
            {
                sb.AppendLine("## Buttons / CTAs");
                foreach (var b in analysis.Buttons)
                    sb.AppendLine($"  - [{b.Type}] {b.Text}");
                sb.AppendLine();
            }

            return sb.ToString().Trim();
        }

        private string? GetAttr(IWebElement el, string attr)
        {
            try { var v = el.GetAttribute(attr); return string.IsNullOrWhiteSpace(v) ? null : v; }
            catch { return null; }
        }

        public void DisposeDriver()
        {
            if (_ownsDriver) _driver?.Quit();
        }
    }

    // ── Model classes ─────────────────────────────────────────────────────────

    public class PageAnalysis
    {
        public string Url                      { get; set; } = string.Empty;
        public string PageTitle                { get; set; } = string.Empty;
        public string Summary                  { get; set; } = string.Empty;
        public List<FormInfo> Forms            { get; set; } = new();
        public List<InputInfo> Inputs          { get; set; } = new();
        public List<ButtonInfo> Buttons        { get; set; } = new();
        public List<NavLinkInfo> NavigationLinks { get; set; } = new();
        public List<string> PageSections       { get; set; } = new();
    }

    public class FormInfo
    {
        public string Action           { get; set; } = string.Empty;
        public string Method           { get; set; } = string.Empty;
        public List<InputInfo> Inputs  { get; set; } = new();
    }

    public class InputInfo
    {
        public string Type        { get; set; } = string.Empty;
        public string Name        { get; set; } = string.Empty;
        public string Placeholder { get; set; } = string.Empty;
        public bool IsRequired    { get; set; }
    }

    public class ButtonInfo
    {
        public string Text { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Href { get; set; } = string.Empty;
    }

    public class NavLinkInfo
    {
        public string Text { get; set; } = string.Empty;
        public string Href { get; set; } = string.Empty;
    }
}
