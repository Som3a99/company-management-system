using ERP.BLL.Common;
using ERP.BLL.DTOs;
using ERP.BLL.Interfaces;
using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.ViewModels.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using System.Security.Claims;
using TaskStatus = ERP.DAL.Models.TaskStatus;

namespace Tests.Controllers;

public class TaskBoardControllerTests : IDisposable
{
    private readonly Mock<ITaskService> _taskService = new();
    private readonly Mock<ITaskRiskService> _riskService = new();
    private readonly Mock<IWorkloadService> _workloadService = new();
    private readonly Mock<ITaskDescriptionService> _descService = new();
    private readonly Mock<ITaskAssignmentSuggestionService> _suggestionService = new();
    private readonly ApplicationDbContext _context;
    private readonly TaskBoardController _controller;
    private const string UserId = "pm-user-1";

    public TaskBoardControllerTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new ApplicationDbContext(options);

        _controller = new TaskBoardController(
            _taskService.Object, _context, _riskService.Object,
            _workloadService.Object, _descService.Object, _suggestionService.Object);

        SetUser(UserId);
    }

    public void Dispose()
    {
        _context.Dispose();
    }

    private void SetUser(string? userId)
    {
        var claims = new List<Claim>();
        if (userId != null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            claims.Add(new Claim(ClaimTypes.Role, "CEO"));
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, userId != null ? "TestAuth" : null))
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
    }

    // ── Index ──

    [Fact]
    public async Task Index_ReturnsViewWithTasks()
    {
        var tasks = new List<TaskItem>
        {
            new() { Id = 1, Title = "Task 1", Status = TaskStatus.New, RowVersion = new byte[8], Comments = new List<TaskComment>() }
        };
        _taskService.Setup(s => s.GetTasksForUserAsync(It.IsAny<TaskQueryRequest>(), UserId))
            .ReturnsAsync(new PagedResult<TaskItem>(tasks, 1, 1, 10));
        _taskService.Setup(s => s.GetStatusCountsAsync(null, null, UserId))
            .ReturnsAsync(new Dictionary<TaskStatus, int>());
        _riskService.Setup(r => r.CalculateRisk(It.IsAny<TaskItem>()))
            .Returns(new TaskRiskResult { Level = "Low", Score = 0 });

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Index_NoUser_ReturnsChallenge()
    {
        SetUser(null);

        var result = await _controller.Index();

        result.Should().BeOfType<ChallengeResult>();
    }

    // ── Create GET ──

    [Fact]
    public async Task Create_Get_ReturnsView()
    {
        var result = await _controller.Create();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create POST valid ──

    [Fact]
    public async Task Create_Post_ValidModel_RedirectsToDetails()
    {
        var vm = new TaskUpsertViewModel
        {
            Title = "New Task",
            ProjectId = 1,
            AssignedToEmployeeId = 1,
            Priority = TaskPriority.Medium
        };
        var task = new TaskItem { Id = 10, Title = "New Task", RowVersion = new byte[8], Comments = new List<TaskComment>() };
        _taskService.Setup(s => s.CreateTaskAsync(It.IsAny<CreateTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskItem>.Success(task));

        var result = await _controller.Create(vm);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── Create POST invalid ──

    [Fact]
    public async Task Create_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("Title", "Required");
        var vm = new TaskUpsertViewModel();

        var result = await _controller.Create(vm);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET found ──

    [Fact]
    public async Task Edit_Get_ExistingTask_ReturnsView()
    {
        var task = new TaskItem
        {
            Id = 1, Title = "T1", ProjectId = 1, Status = TaskStatus.InProgress,
            RowVersion = new byte[8], Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.GetTaskByIdAsync(1, UserId)).ReturnsAsync(task);

        var result = await _controller.Edit(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET not found ──

    [Fact]
    public async Task Edit_Get_NonExistent_ReturnsNotFound()
    {
        _taskService.Setup(s => s.GetTaskByIdAsync(999, UserId)).ReturnsAsync((TaskItem?)null);

        var result = await _controller.Edit(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Edit GET completed task ──

    [Fact]
    public async Task Edit_Get_CompletedTask_RedirectsToDetails()
    {
        var task = new TaskItem
        {
            Id = 1, Title = "T1", Status = TaskStatus.Completed,
            RowVersion = new byte[8], Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.GetTaskByIdAsync(1, UserId)).ReturnsAsync(task);

        var result = await _controller.Edit(1);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── Delete GET ──

    [Fact]
    public async Task Delete_Get_ExistingTask_ReturnsView()
    {
        var task = new TaskItem
        {
            Id = 1, Title = "T1", RowVersion = new byte[8], Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.GetTaskByIdAsync(1, UserId)).ReturnsAsync(task);

        var result = await _controller.Delete(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── DeleteConfirmed ──

    [Fact]
    public async Task DeleteConfirmed_Success_RedirectsToIndex()
    {
        _taskService.Setup(s => s.DeleteTaskAsync(1, null, UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.DeleteConfirmed(1, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    [Fact]
    public async Task DeleteConfirmed_Failure_RedirectsToDelete()
    {
        _taskService.Setup(s => s.DeleteTaskAsync(1, null, UserId))
            .ReturnsAsync(TaskOperationResult.NotFound());

        var result = await _controller.DeleteConfirmed(1, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Delete");
    }

    // ── Details ──

    [Fact]
    public async Task Details_ExistingTask_ReturnsView()
    {
        var task = new TaskItem
        {
            Id = 1, Title = "T1", Status = TaskStatus.InProgress,
            RowVersion = new byte[8], Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.GetTaskByIdAsync(1, UserId)).ReturnsAsync(task);

        var result = await _controller.Details(1);

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Details_NonExistent_ReturnsNotFound()
    {
        _taskService.Setup(s => s.GetTaskByIdAsync(999, UserId)).ReturnsAsync((TaskItem?)null);

        var result = await _controller.Details(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Assign ──

    [Fact]
    public async Task Assign_Success_RedirectsToDetails()
    {
        _taskService.Setup(s => s.ReassignTaskAsync(It.IsAny<ReassignTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.Assign(1, 5, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── Unassign ──

    [Fact]
    public async Task Unassign_Success_RedirectsToDetails()
    {
        _taskService.Setup(s => s.UnassignTaskAsync(It.IsAny<UnassignTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.Unassign(1, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── UpdateStatus ──

    [Fact]
    public async Task UpdateStatus_Success_RedirectsToDetails()
    {
        _taskService.Setup(s => s.UpdateTaskStatusAsync(It.IsAny<UpdateTaskStatusRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.UpdateStatus(1, TaskStatus.InProgress, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    [Fact]
    public async Task UpdateStatus_Failure_RedirectsToDetailsWithError()
    {
        _taskService.Setup(s => s.UpdateTaskStatusAsync(It.IsAny<UpdateTaskStatusRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Invalid("Invalid transition"));

        var result = await _controller.UpdateStatus(1, TaskStatus.Completed, null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── AddComment ──

    [Fact]
    public async Task AddComment_Success_RedirectsToDetails()
    {
        var comment = new TaskComment { Id = 1, Content = "Test", UserId = UserId, CreatedAt = DateTime.UtcNow };
        _taskService.Setup(s => s.AddCommentAsync(It.IsAny<AddTaskCommentRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskComment>.Success(comment));

        var result = await _controller.AddComment(1, "Test comment", null);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Details");
    }

    // ── GenerateDescription ──

    [Fact]
    public async Task GenerateDescription_WithTitle_ReturnsJson()
    {
        var req = new GenerateTaskDescriptionRequest { Title = "Build API" };
        _descService.Setup(s => s.GenerateDescriptionAsync(req)).ReturnsAsync("Generated desc");

        var result = await _controller.GenerateDescription(req);

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task GenerateDescription_EmptyTitle_ReturnsBadRequest()
    {
        var req = new GenerateTaskDescriptionRequest { Title = "" };

        var result = await _controller.GenerateDescription(req);

        result.Should().BeOfType<BadRequestObjectResult>();
    }
}
