using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.BLL.Services;
using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Tests.Infrastructure;
using TaskStatus = ERP.DAL.Models.TaskStatus;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 5: Task Board &amp; Task Management tests.
    /// Maps to manual test plan scenarios 5.1–5.16.
    /// Unit tests for TaskService business logic.
    /// </summary>
    public class TaskManagementTests
    {
        // ══════════════════════════════════════════════════════
        //  5.2 & 5.3: Create task validation
        // ══════════════════════════════════════════════════════

        [Fact]
        public async Task CreateTask_EmptyTitle_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            var request = new CreateTaskRequest("  ", "desc", 1, 1, TaskPriority.Medium, null, null, 2m);
            var result = await service.CreateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Task title is required.");
        }

        [Fact]
        public async Task CreateTask_DueDateBeforeStartDate_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            var request = new CreateTaskRequest(
                "Valid Title", "desc", 1, 1, TaskPriority.Medium,
                DueDate: DateTime.UtcNow.AddDays(-5),
                StartDate: DateTime.UtcNow,
                EstimatedHours: 8m);

            var result = await service.CreateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Due date cannot be before start date.");
        }

        [Fact]
        public async Task CreateTask_NegativeEstimatedHours_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            var request = new CreateTaskRequest(
                "Valid Title", "desc", 1, 1, TaskPriority.Medium,
                null, null, -5m);

            var result = await service.CreateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Estimated hours cannot be negative.");
        }

        [Fact]
        public async Task CreateTask_ProjectNotFound_ReturnsNotFound()
        {
            using var db = TestDbContextFactory.Create();
            var projectRepo = new Mock<IProjectRepository>();
            projectRepo.Setup(x => x.GetByIdAsync(1)).ReturnsAsync((Project?)null);

            var service = CreateService(db, projectRepo: projectRepo);

            var request = new CreateTaskRequest("Title", "desc", 1, 1, TaskPriority.Medium, null, null, 8m);
            var result = await service.CreateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Project not found.");
        }

        // ── 5.4: Employee not on project ──

        [Fact]
        public async Task CreateTask_EmployeeNotOnProject_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var projectRepo = new Mock<IProjectRepository>();
            projectRepo.Setup(x => x.GetByIdAsync(1))
                .ReturnsAsync(new Project { Id = 1, ProjectManagerId = 10, DepartmentId = 1, ProjectCode = "P1", ProjectName = "P1" });

            var employeeRepo = new Mock<IEmployeeRepository>();
            employeeRepo.Setup(x => x.GetByIdAsync(5))
                .ReturnsAsync(MakeEmployee(5));

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.IsEmployeeAssignedToProjectAsync(5, 1)).ReturnsAsync(false);

            var accessor = TestHttpContextFactory.CreateAccessor(
                claims: new[] { new System.Security.Claims.Claim("EmployeeId", "10") },
                roles: new[] { "CEO" });

            var service = CreateService(db, taskRepo, projectRepo, employeeRepo, accessor);

            var request = new CreateTaskRequest("Title", "desc", 1, 5, TaskPriority.Medium, null, null, 8m);
            var result = await service.CreateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Employee must be assigned to the same project.");
        }

        // ── 5.3: Forbidden for non-PM user ──

        [Fact]
        public async Task CreateTask_NonPmNonCeo_ReturnsForbidden()
        {
            using var db = TestDbContextFactory.Create();
            var projectRepo = new Mock<IProjectRepository>();
            projectRepo.Setup(x => x.GetByIdAsync(1))
                .ReturnsAsync(new Project { Id = 1, ProjectManagerId = 999, DepartmentId = 1, ProjectCode = "P1", ProjectName = "P1" });

            var employeeRepo = new Mock<IEmployeeRepository>();
            employeeRepo.Setup(x => x.GetByIdAsync(5)).ReturnsAsync(MakeEmployee(5));

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.IsEmployeeAssignedToProjectAsync(5, 1)).ReturnsAsync(true);

            var accessor = TestHttpContextFactory.CreateAccessor(
                claims: new[] { new System.Security.Claims.Claim("EmployeeId", "10") },
                roles: new[] { "ProjectManager" });

            var service = CreateService(db, taskRepo, projectRepo, employeeRepo, accessor);

            var request = new CreateTaskRequest("T", "D", 1, 5, TaskPriority.Low, null, null, 1m);
            var result = await service.CreateTaskAsync(request, "user-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Forbidden.");
        }

        // ══════════════════════════════════════════════════════
        //  5.5 & 5.6 & 5.7: Status transitions
        // ══════════════════════════════════════════════════════

        [Theory]
        [InlineData(TaskStatus.New, TaskStatus.InProgress, true)]
        [InlineData(TaskStatus.New, TaskStatus.Cancelled, true)]
        [InlineData(TaskStatus.InProgress, TaskStatus.Blocked, true)]
        [InlineData(TaskStatus.InProgress, TaskStatus.Completed, true)]
        [InlineData(TaskStatus.Blocked, TaskStatus.InProgress, true)]
        [InlineData(TaskStatus.Blocked, TaskStatus.Cancelled, true)]
        [InlineData(TaskStatus.New, TaskStatus.Completed, false)]        // 5.7: Invalid
        [InlineData(TaskStatus.New, TaskStatus.Blocked, false)]
        [InlineData(TaskStatus.Completed, TaskStatus.InProgress, false)] // Terminal state
        [InlineData(TaskStatus.Completed, TaskStatus.New, false)]
        [InlineData(TaskStatus.Cancelled, TaskStatus.InProgress, false)] // Terminal state
        [InlineData(TaskStatus.Cancelled, TaskStatus.New, false)]
        public void IsValidTransition_ReturnsExpected(TaskStatus from, TaskStatus to, bool expected)
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            service.IsValidTransition(from, to).Should().Be(expected);
        }

        [Fact]
        public void IsValidTransition_SameStatus_IsAllowed()
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            service.IsValidTransition(TaskStatus.InProgress, TaskStatus.InProgress).Should().BeTrue();
        }

        // ══════════════════════════════════════════════════════
        //  5.8: Cannot edit completed/cancelled tasks
        // ══════════════════════════════════════════════════════

        [Fact]
        public async Task UpdateTask_CompletedTask_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var completedTask = MakeTaskItem(TaskStatus.Completed);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(completedTask.Id))
                .ReturnsAsync(completedTask);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new UpdateTaskRequest(
                completedTask.Id, "NewTitle", "desc", TaskPriority.High,
                null, null, 8m);

            var result = await service.UpdateTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Completed or closed tasks cannot be edited.");
        }

        [Fact]
        public async Task UpdateTaskStatus_CompletedTask_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var completedTask = MakeTaskItem(TaskStatus.Completed);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(completedTask.Id))
                .ReturnsAsync(completedTask);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new UpdateTaskStatusRequest(completedTask.Id, TaskStatus.InProgress);
            var result = await service.UpdateTaskStatusAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Contain("Completed or closed tasks cannot be edited.");
        }

        [Fact]
        public async Task UpdateTaskStatus_CancelledTask_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var cancelledTask = MakeTaskItem(TaskStatus.Cancelled);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(cancelledTask.Id))
                .ReturnsAsync(cancelledTask);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new UpdateTaskStatusRequest(cancelledTask.Id, TaskStatus.InProgress);
            var result = await service.UpdateTaskStatusAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Contain("Completed or closed tasks cannot be edited.");
        }

        // ── 5.7: Invalid transition New → Completed ──

        [Fact]
        public async Task UpdateTaskStatus_InvalidTransition_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.New);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id))
                .ReturnsAsync(task);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new UpdateTaskStatusRequest(task.Id, TaskStatus.Completed);
            var result = await service.UpdateTaskStatusAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Invalid status transition.");
        }

        // ══════════════════════════════════════════════════════
        //  5.9: Reassign task
        // ══════════════════════════════════════════════════════

        [Fact]
        public async Task ReassignTask_EmployeeNotOnProject_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.InProgress);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id)).ReturnsAsync(task);
            taskRepo.Setup(x => x.IsEmployeeAssignedToProjectAsync(99, 1)).ReturnsAsync(false);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new ReassignTaskRequest(task.Id, 99);
            var result = await service.ReassignTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Employee must be assigned to the same project.");
        }

        [Fact]
        public async Task ReassignTask_CompletedTask_ReturnsLocked()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.Completed);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id)).ReturnsAsync(task);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new ReassignTaskRequest(task.Id, 5);
            var result = await service.ReassignTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Contain("Completed or closed tasks cannot be edited.");
        }

        // ── 5.10: Unassign task ──

        [Fact]
        public async Task UnassignTask_CompletedTask_ReturnsLocked()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.Completed);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id)).ReturnsAsync(task);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new UnassignTaskRequest(task.Id);
            var result = await service.UnassignTaskAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Contain("Completed or closed tasks cannot be edited.");
        }

        // ── 5.11: Delete task (not found) ──

        [Fact]
        public async Task DeleteTask_NotFound_ReturnsNotFound()
        {
            using var db = TestDbContextFactory.Create();
            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(999)).ReturnsAsync((TaskItem?)null);

            var service = CreateService(db, taskRepo: taskRepo);

            var result = await service.DeleteTaskAsync(999, null, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Not found.");
        }

        // ── 5.12 & 5.13: Comments ──

        [Fact]
        public async Task AddComment_EmptyContent_ReturnsInvalid()
        {
            using var db = TestDbContextFactory.Create();
            var service = CreateService(db);

            var request = new AddTaskCommentRequest(1, "  ");
            var result = await service.AddCommentAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Be("Comment content is required.");
        }

        [Fact]
        public async Task AddComment_CompletedTask_ReturnsLocked()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.Completed);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id)).ReturnsAsync(task);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor);

            var request = new AddTaskCommentRequest(task.Id, "Some comment");
            var result = await service.AddCommentAsync(request, "u-1");

            result.Succeeded.Should().BeFalse();
            result.Error.Should().Contain("Completed or closed tasks cannot be edited.");
        }

        // ══════════════════════════════════════════════════════
        //  5.6: Completing a task sets CompletedAt
        // ══════════════════════════════════════════════════════

        [Fact]
        public async Task UpdateTaskStatus_ToCompleted_SetsCompletedAt()
        {
            using var db = TestDbContextFactory.Create();
            var task = MakeTaskItem(TaskStatus.InProgress);

            var taskRepo = new Mock<ITaskRepository>();
            taskRepo.Setup(x => x.GetTaskWithScopeDataAsync(task.Id)).ReturnsAsync(task);

            var uow = new Mock<IUnitOfWork>();
            uow.Setup(x => x.CompleteAsync()).ReturnsAsync(1);

            var accessor = TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" });
            var service = CreateService(db, taskRepo: taskRepo, accessor: accessor, unitOfWork: uow);

            var request = new UpdateTaskStatusRequest(task.Id, TaskStatus.Completed);
            var result = await service.UpdateTaskStatusAsync(request, "u-1");

            result.Succeeded.Should().BeTrue();
            task.Status.Should().Be(TaskStatus.Completed);
            task.CompletedAt.Should().NotBeNull();
        }

        // ══════════════════════════════════════════════════════
        //  Helper methods
        // ══════════════════════════════════════════════════════

        private static TaskService CreateService(
            ApplicationDbContext db,
            Mock<ITaskRepository>? taskRepo = null,
            Mock<IProjectRepository>? projectRepo = null,
            Mock<IEmployeeRepository>? employeeRepo = null,
            Microsoft.AspNetCore.Http.IHttpContextAccessor? accessor = null,
            Mock<IUnitOfWork>? unitOfWork = null)
        {
            return new TaskService(
                taskRepo?.Object ?? Mock.Of<ITaskRepository>(),
                projectRepo?.Object ?? Mock.Of<IProjectRepository>(),
                employeeRepo?.Object ?? Mock.Of<IEmployeeRepository>(),
                unitOfWork?.Object ?? Mock.Of<IUnitOfWork>(),
                accessor ?? TestHttpContextFactory.CreateAccessor(),
                db,
                new PassthroughCacheService(),
                Mock.Of<ILogger<TaskService>>(),
                Mock.Of<INotificationService>(),
                Mock.Of<ITaskRiskService>());
        }

        private static Employee MakeEmployee(int id) => new()
        {
            Id = id,
            FirstName = "Test",
            LastName = "Employee",
            Email = $"emp{id}@test.local",
            PhoneNumber = "1234567",
            Position = "Dev",
            ImageUrl = "img.jpg",
            Gender = Gender.Male
        };

        private static TaskItem MakeTaskItem(TaskStatus status, int id = 1) => new()
        {
            Id = id,
            Title = "Test Task",
            ProjectId = 1,
            Project = new Project { Id = 1, ProjectManagerId = 10, DepartmentId = 1, ProjectCode = "P1", ProjectName = "P1" },
            AssignedToEmployeeId = 5,
            AssignedToEmployee = new Employee
            {
                Id = 5, FirstName = "A", LastName = "B", Email = "a@x.com",
                PhoneNumber = "1234567", Position = "Dev", ImageUrl = "x", Gender = Gender.Male,
                ApplicationUserId = "uid-5"
            },
            CreatedByUserId = "u-creator",
            Status = status,
            Priority = TaskPriority.Medium,
            CreatedAt = DateTime.UtcNow.AddDays(-10),
            UpdatedAt = DateTime.UtcNow.AddDays(-1)
        };
    }
}
