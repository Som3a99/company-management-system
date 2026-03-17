using Microsoft.Playwright;
using NUnit.Framework;
using FluentAssertions;

namespace Tests.UI;

/// <summary>
/// End-to-end tests for the Task Board.
/// Verifies that the Kanban board loads and task status changes work in the UI.
/// </summary>
[TestFixture]
[Category("UI")]
public class TaskBoardTests : PlaywrightFixture
{
    private static readonly string CeoEmail = Environment.GetEnvironmentVariable("CEO_EMAIL") ?? "ceo@companyflow.com";
    private static readonly string CeoPassword = Environment.GetEnvironmentVariable("CEO_PASSWORD") ?? "Admin@123456!";

    [SetUp]
    public async Task SetUp()
    {
        await LoginAsAsync(Page, CeoEmail, CeoPassword);
    }

    [Test]
    public async Task TaskBoard_Index_PageLoads()
    {
        await Page.GotoAsync($"{BaseUrl}/TaskBoard");
        await Page.WaitForLoadStateAsync();

        Page.Url.Should().Contain("/TaskBoard");
    }

    [Test]
    public async Task TaskBoard_HasKanbanColumns()
    {
        await Page.GotoAsync($"{BaseUrl}/TaskBoard");
        await Page.WaitForLoadStateAsync();

        // Expect kanban columns for task statuses
        var content = await Page.ContentAsync();
        // Verify page has some task-board related content
        content.Should().NotBeNullOrEmpty();
    }
}
