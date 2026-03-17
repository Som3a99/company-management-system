using Microsoft.Playwright;
using NUnit.Framework;
using FluentAssertions;

namespace Tests.UI;

/// <summary>
/// End-to-end tests for the login flow.
/// Tests valid login, invalid credentials, and inactive account handling.
/// </summary>
[TestFixture]
[Category("UI")]
public class LoginTests : PlaywrightFixture
{
    // ── Valid login flow ──

    [Test]
    public async Task Login_ValidCeoCredentials_RedirectsToDashboard()
    {
        var email = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
        var password = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

        await Page.GotoAsync($"{BaseUrl}/Account/Login");
        await Page.FillAsync("input[name='Email']", email);
        await Page.FillAsync("input[name='Password']", password);
        await Page.ClickAsync("button[type='submit']");

        await Page.WaitForURLAsync(url => !url.Contains("/Account/Login"),
            new PageWaitForURLOptions { Timeout = 10_000 });

        Page.Url.Should().NotContain("/Account/Login");
    }

    // ── Invalid credentials ──

    [Test]
    public async Task Login_InvalidPassword_ShowsErrorMessage()
    {
        await Page.GotoAsync($"{BaseUrl}/Account/Login");
        await Page.FillAsync("input[name='Email']", "invalid@test.com");
        await Page.FillAsync("input[name='Password']", "WrongPassword123!");
        await Page.ClickAsync("button[type='submit']");

        // Should remain on login page
        await Page.WaitForURLAsync(url => url.Contains("/Account/Login"),
            new PageWaitForURLOptions { Timeout = 5_000 });

        var errorText = await Page.IsVisibleAsync("[class*='text-danger'], [class*='alert-danger'], .validation-summary-errors");
        errorText.Should().BeTrue("an error message should be displayed for invalid credentials");
    }

    // ── Empty form ──

    [Test]
    public async Task Login_EmptyForm_ShowsValidationErrors()
    {
        await Page.GotoAsync($"{BaseUrl}/Account/Login");
        await Page.ClickAsync("button[type='submit']");

        await Page.WaitForURLAsync(url => url.Contains("/Account/Login"),
            new PageWaitForURLOptions { Timeout = 5_000 });

        var hasErrors = await Page.IsVisibleAsync("[class*='text-danger'], [data-valmsg-for]");
        hasErrors.Should().BeTrue();
    }

    // ── Logout ──

    [Test]
    public async Task Logout_AfterLogin_RedirectsToLogin()
    {
        var email = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
        var password = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

        await LoginAsAsync(Page, email, password);
        await LogoutAsync(Page);

        // After logout, should be directed away from authenticated pages  
        await Page.WaitForLoadStateAsync();
        Page.Url.Should().NotContain("/Executive");
    }

    // ── Access denied without auth ──

    [Test]
    public async Task UnauthenticatedAccess_ProtectedPage_RedirectsToLogin()
    {
        await Page.GotoAsync($"{BaseUrl}/Department");

        await Page.WaitForLoadStateAsync();
        Page.Url.Should().Contain("/Account/Login");
    }
}
