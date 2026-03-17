using ERP.BLL.Common;
using ERP.BLL.DTOs;
using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Security.Claims;
using TaskStatus = ERP.DAL.Models.TaskStatus;
using static ERP.PL.Controllers.TasksController;

namespace Tests.Controllers;

public class TasksControllerTests
{
    private readonly Mock<ITaskService> _taskService = new();
    private readonly Mock<ITaskDescriptionService> _descService = new();
    private readonly TasksController _controller;
    private const string UserId = "pm-user-1";

    public TasksControllerTests()
    {
        _controller = new TasksController(_taskService.Object, _descService.Object);
        SetUser(UserId);
    }

    private void SetUser(string? userId)
    {
        var claims = new List<Claim>();
        if (userId != null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, userId != null ? "TestAuth" : null))
            }
        };
    }

    // ── CreateTask ──

    [Fact]
    public async Task CreateTask_Success_ReturnsCreated()
    {
        var dto = new CreateTaskDto("Task 1", "Desc", 1, 1, TaskPriority.High, null, null, null);
        var task = new TaskItem
        {
            Id = 10, Title = "Task 1", ProjectId = 1, Status = TaskStatus.New,
            CreatedAt = DateTime.UtcNow, RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.CreateTaskAsync(It.IsAny<CreateTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskItem>.Success(task));

        var result = await _controller.CreateTask(dto);

        result.Should().BeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task CreateTask_Failure_ReturnsError()
    {
        var dto = new CreateTaskDto("Task 1", null, 1, 1, TaskPriority.Medium, null, null, null);
        _taskService.Setup(s => s.CreateTaskAsync(It.IsAny<CreateTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskItem>.Invalid("Title is required."));

        var result = await _controller.CreateTask(dto);

        result.Should().BeOfType<ObjectResult>();
    }

    [Fact]
    public async Task CreateTask_NoUser_ReturnsUnauthorized()
    {
        SetUser(null);
        var dto = new CreateTaskDto("Task", null, 1, 1, TaskPriority.Low, null, null, null);

        var result = await _controller.CreateTask(dto);

        result.Should().BeOfType<UnauthorizedResult>();
    }

    // ── GetTask ──

    [Fact]
    public async Task GetTask_Found_ReturnsOk()
    {
        var task = new TaskItem
        {
            Id = 1, Title = "T1", ProjectId = 1, Status = TaskStatus.InProgress,
            RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            Comments = new List<TaskComment>()
        };
        _taskService.Setup(s => s.GetTaskByIdAsync(1, UserId)).ReturnsAsync(task);

        var result = await _controller.GetTask(1);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GetTask_NotFound_ReturnsNotFound()
    {
        _taskService.Setup(s => s.GetTaskByIdAsync(999, UserId)).ReturnsAsync((TaskItem?)null);

        var result = await _controller.GetTask(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── UpdateTask ──

    [Fact]
    public async Task UpdateTask_Success_ReturnsNoContent()
    {
        var dto = new UpdateTaskDto("Updated", null, TaskPriority.High, null, null, null, null);
        _taskService.Setup(s => s.UpdateTaskAsync(It.IsAny<UpdateTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.UpdateTask(1, dto);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task UpdateTask_Failure_ReturnsError()
    {
        var dto = new UpdateTaskDto("Updated", null, TaskPriority.Medium, null, null, null, null);
        _taskService.Setup(s => s.UpdateTaskAsync(It.IsAny<UpdateTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.NotFound());

        var result = await _controller.UpdateTask(1, dto);

        result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(404);
    }

    // ── UpdateStatus ──

    [Fact]
    public async Task UpdateStatus_Success_ReturnsNoContent()
    {
        var dto = new UpdateTaskStatusDto(TaskStatus.InProgress, null);
        _taskService.Setup(s => s.UpdateTaskStatusAsync(It.IsAny<UpdateTaskStatusRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.UpdateStatus(1, dto);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task UpdateStatus_Forbidden_Returns403()
    {
        var dto = new UpdateTaskStatusDto(TaskStatus.Completed, null);
        _taskService.Setup(s => s.UpdateTaskStatusAsync(It.IsAny<UpdateTaskStatusRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Forbidden());

        var result = await _controller.UpdateStatus(1, dto);

        result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(403);
    }

    // ── UpdateAssignment ──

    [Fact]
    public async Task UpdateAssignment_Success_ReturnsNoContent()
    {
        var dto = new ReassignTaskDto(2, null);
        _taskService.Setup(s => s.ReassignTaskAsync(It.IsAny<ReassignTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.UpdateAssignment(1, dto);

        result.Should().BeOfType<NoContentResult>();
    }

    // ── Unassign ──

    [Fact]
    public async Task Unassign_Success_ReturnsNoContent()
    {
        var dto = new RowVersionDto(null);
        _taskService.Setup(s => s.UnassignTaskAsync(It.IsAny<UnassignTaskRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.Unassign(1, dto);

        result.Should().BeOfType<NoContentResult>();
    }

    // ── DeleteTask ──

    [Fact]
    public async Task DeleteTask_Success_ReturnsNoContent()
    {
        var dto = new RowVersionDto(null);
        _taskService.Setup(s => s.DeleteTaskAsync(1, null, UserId))
            .ReturnsAsync(TaskOperationResult.Success());

        var result = await _controller.DeleteTask(1, dto);

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task DeleteTask_NotFound_Returns404()
    {
        var dto = new RowVersionDto(null);
        _taskService.Setup(s => s.DeleteTaskAsync(999, null, UserId))
            .ReturnsAsync(TaskOperationResult.NotFound());

        var result = await _controller.DeleteTask(999, dto);

        result.Should().BeOfType<ObjectResult>()
            .Which.StatusCode.Should().Be(404);
    }

    // ── AddComment ──

    [Fact]
    public async Task AddComment_Success_ReturnsOk()
    {
        var dto = new AddTaskCommentDto("Great progress!");
        var comment = new TaskComment { Id = 1, Content = "Great progress!", CreatedAt = DateTime.UtcNow, UserId = UserId };
        _taskService.Setup(s => s.AddCommentAsync(It.IsAny<AddTaskCommentRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskComment>.Success(comment));

        var result = await _controller.AddComment(1, dto);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task AddComment_Failure_ReturnsError()
    {
        var dto = new AddTaskCommentDto("Test");
        _taskService.Setup(s => s.AddCommentAsync(It.IsAny<AddTaskCommentRequest>(), UserId))
            .ReturnsAsync(TaskOperationResult<TaskComment>.NotFound());

        var result = await _controller.AddComment(1, dto);

        result.Should().BeOfType<ObjectResult>();
    }

    // ── ListTasks ──

    [Fact]
    public async Task ListTasks_ReturnsOkWithPagedResult()
    {
        var dto = new TaskQueryDto();
        var paged = new PagedResult<TaskItem>(
            new List<TaskItem>
            {
                new() { Id = 1, Title = "T1", ProjectId = 1, Status = TaskStatus.New, RowVersion = new byte[8], Comments = new List<TaskComment>() }
            }, 1, 1, 10);
        _taskService.Setup(s => s.GetTasksForUserAsync(It.IsAny<TaskQueryRequest>(), UserId))
            .ReturnsAsync(paged);

        var result = await _controller.ListTasks(dto);

        result.Should().BeOfType<OkObjectResult>();
    }

    // ── GenerateDescription ──

    [Fact]
    public async Task GenerateDescription_WithTitle_ReturnsOk()
    {
        var req = new GenerateTaskDescriptionRequest { Title = "Build API" };
        _descService.Setup(s => s.GenerateDescriptionAsync(req)).ReturnsAsync("Generated description");

        var result = await _controller.GenerateDescription(req);

        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GenerateDescription_EmptyTitle_ReturnsBadRequest()
    {
        var req = new GenerateTaskDescriptionRequest { Title = "" };

        var result = await _controller.GenerateDescription(req);

        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task GenerateDescription_NullRequest_ReturnsBadRequest()
    {
        var result = await _controller.GenerateDescription(null!);

        result.Should().BeOfType<BadRequestObjectResult>();
    }
}
