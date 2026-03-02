<!-- Use this file to provide workspace-specific custom instructions to Copilot. For more details, visit https://code.visualstudio.com/docs/copilot/copilot-customization#_use-a-githubcopilotinstructionsmd-file -->

## SeleniumTestProject Custom Instructions

This is a C# Selenium NUnit test automation project using the Page Object Model pattern.

### Project Structure
- `Pages/` - Page Object Model classes that encapsulate UI interactions
- `Tests/` - NUnit test classes that contain test cases
- `SeleniumTestProject.csproj` - Project file with NuGet dependencies

### Key Technologies
- Selenium WebDriver 4.25.0
- NUnit 4.2.2 (Test Framework)
- WebDriverManager 2.18.1 (Automatic driver management)
- .NET 8.0

### Development Guidelines
- Follow the Page Object Model pattern: all page interactions go in the Pages folder
- Use WebDriverWait for explicit waits rather than Thread.Sleep
- Keep test assertions focused and descriptive
- Use the Properties folder for assembly information
