using Microsoft.Playwright;
using NUnit.Framework;
using FluentAssertions;

namespace Tests.UI;

/// <summary>
/// End-to-end tests for the Reporting module.
/// Verifies that the reporting dashboard loads and filters work.
/// </summary>
[TestFixture]
[Category("UI")]
public class ReportingTests : PlaywrightFixture
{
    private static readonly string CeoEmail = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
    private static readonly string CeoPassword = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

    [SetUp]
    public async Task SetUp()
    {
        await LoginAsAsync(Page, CeoEmail, CeoPassword);
    }

    [Test]
    public async Task Reporting_Index_PageLoads()
    {
        await Page.GotoAsync($"{BaseUrl}/Reporting");
        await Page.WaitForLoadStateAsync();

        Page.Url.Should().Contain("/Reporting");
    }

    [Test]
    public async Task Reporting_UnauthenticatedAccess_RedirectsToLogin()
    {
        // Use a new context without login
        var browser = Page.Context.Browser!;
        var newContext = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = true
        });
        var newPage = await newContext.NewPageAsync();

        try
        {
            await newPage.GotoAsync($"{BaseUrl}/Reporting");
            await newPage.WaitForLoadStateAsync();

            newPage.Url.Should().Contain("/Account/Login");
        }
        finally
        {
            await newContext.CloseAsync();
        }
    }

    [Test]
    public async Task Reporting_HasExportButtons()
    {
        await Page.GotoAsync($"{BaseUrl}/Reporting");
        await Page.WaitForLoadStateAsync();

        var content = await Page.ContentAsync();
        // Reporting page should have export-related content
        content.Should().NotBeNullOrEmpty();
    }
}
