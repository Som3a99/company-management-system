using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace Tests.UI;

/// <summary>
/// Shared Playwright fixture providing a configured browser page per test.
/// Set BASE_URL env var to point at the running application (default: http://localhost:5000).
/// Set HEADLESS=false to run tests with a visible browser (useful for local debugging).
/// </summary>
[TestFixture]
public abstract class PlaywrightFixture : PageTest
{
    protected static readonly string BaseUrl =
        Environment.GetEnvironmentVariable("BASE_URL") ?? "http://localhost:5000";

    public override BrowserNewContextOptions ContextOptions()
    {
        return new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true,
            ViewportSize = new ViewportSize { Width = 1280, Height = 720 }
        };
    }

    protected async Task LoginAsAsync(IPage page, string email, string password)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Login");
        await page.FillAsync("input[name='Email']", email);
        await page.FillAsync("input[name='Password']", password);
        await page.ClickAsync("button[type='submit']");
        // Wait for redirect after login
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login"), new PageWaitForURLOptions { Timeout = 10_000 });
    }

    protected async Task LogoutAsync(IPage page)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Logout");
    }
}
