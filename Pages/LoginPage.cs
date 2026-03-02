using OpenQA.Selenium;

namespace LoginPage
{
    public class LoginPage
    {
        private readonly IWebDriver driver;

        public LoginPage(IWebDriver driver)
        {
            this.driver = driver;
        }

        public IWebElement UsernameField => driver.FindElement(By.CssSelector("#user-name"));

        public IWebElement PasswordField => driver.FindElement(By.CssSelector("#password"));

        public IWebElement LoginbuttonField => driver.FindElement(By.CssSelector("#login-button"));

        public void Login(string username, string password)
        {
            UsernameField.SendKeys(username);
            PasswordField.SendKeys(password);
            LoginbuttonField.Click();
        }
    }
}