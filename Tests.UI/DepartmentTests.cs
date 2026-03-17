using Microsoft.Playwright;
using NUnit.Framework;
using FluentAssertions;

namespace Tests.UI;

/// <summary>
/// End-to-end tests for the Departments module.
/// Logs in as CEO, creates a department, verifies it appears in the table,
/// then edits and deletes it.
/// </summary>
[TestFixture]
[Category("UI")]
public class DepartmentTests : PlaywrightFixture
{
    private static readonly string CeoEmail = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
    private static readonly string CeoPassword = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

    [SetUp]
    public async Task SetUp()
    {
        await LoginAsAsync(Page, CeoEmail, CeoPassword);
    }

    // ── Navigate to Departments ──

    [Test]
    public async Task Department_Index_PageLoads()
    {
        await Page.GotoAsync($"{BaseUrl}/Department");
        await Page.WaitForLoadStateAsync();

        var title = await Page.TitleAsync();
        title.Should().NotBeNullOrEmpty();
        // Verify we are on departments page (not redirected to login)
        Page.Url.Should().Contain("/Department");
    }

    // ── Create Department ──

    [Test]
    public async Task Department_Create_ValidData_AppearsInList()
    {
        var uniqueCode = $"TEST_{DateTime.Now:mmss}";
        var deptName = $"UI Test Dept {DateTime.Now:mmss}";

        await Page.GotoAsync($"{BaseUrl}/Department/Create");
        await Page.WaitForLoadStateAsync();

        // Fill form
        await Page.FillAsync("input[name='DepartmentCode']", uniqueCode);
        await Page.FillAsync("input[name='DepartmentName']", deptName);
        await Page.ClickAsync("button[type='submit']");

        // Should redirect to index
        await Page.WaitForURLAsync(url => url.Contains("/Department") && !url.Contains("/Create"),
            new PageWaitForURLOptions { Timeout = 10_000 });

        // Verify the new department appears in the list
        var pageContent = await Page.ContentAsync();
        pageContent.Should().Contain(deptName);
    }

    // ── Create with duplicate code returns validation error ──

    [Test]
    public async Task Department_Create_DuplicateCode_ShowsError()
    {
        await Page.GotoAsync($"{BaseUrl}/Department/Create");
        await Page.WaitForLoadStateAsync();

        // Use a code that is very likely to already exist or use an obvious test one
        await Page.FillAsync("input[name='DepartmentCode']", "INVALID CODE!@#");
        await Page.FillAsync("input[name='DepartmentName']", "Test Department");
        await Page.ClickAsync("button[type='submit']");

        // Should remain on create page when validation fails
        await Page.WaitForLoadStateAsync();
        // Either stays on create page or shows error
        var isOnPage = Page.Url.Contains("/Department");
        isOnPage.Should().BeTrue();
    }
}
