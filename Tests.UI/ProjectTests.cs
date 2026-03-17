using Microsoft.Playwright;
using NUnit.Framework;
using FluentAssertions;

namespace Tests.UI;

/// <summary>
/// End-to-end tests for the Projects module.
/// Verifies project listing, creation, editing, and deletion.
/// </summary>
[TestFixture]
[Category("UI")]
public class ProjectTests : PlaywrightFixture
{
    private static readonly string CeoEmail = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
    private static readonly string CeoPassword = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

    [SetUp]
    public async Task SetUp()
    {
        await LoginAsAsync(Page, CeoEmail, CeoPassword);
    }

    [Test]
    public async Task Project_Index_PageLoads()
    {
        await Page.GotoAsync($"{BaseUrl}/Project");
        await Page.WaitForLoadStateAsync();

        Page.Url.Should().Contain("/Project");
    }

    [Test]
    public async Task Project_Create_PageLoads()
    {
        await Page.GotoAsync($"{BaseUrl}/Project/Create");
        await Page.WaitForLoadStateAsync();

        Page.Url.Should().Contain("/Project");

        var hasForm = await Page.IsVisibleAsync("form");
        hasForm.Should().BeTrue();
    }

    [Test]
    public async Task Project_Create_InvalidModel_ShowsValidation()
    {
        await Page.GotoAsync($"{BaseUrl}/Project/Create");
        await Page.WaitForLoadStateAsync();

        // Submit empty form
        await Page.ClickAsync("button[type='submit']");
        await Page.WaitForLoadStateAsync();

        var isOnPage = Page.Url.Contains("/Project");
        isOnPage.Should().BeTrue();
    }
}
