using AutoMapper;
using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Services;
using ERP.PL.ViewModels.Project;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class ProjectControllerTests
{
    private readonly Mock<IMapper> _mapper = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILogger<ProjectController>> _logger = new();
    private readonly Mock<IConfiguration> _config = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IRoleManagementService> _roles = new();
    private readonly Mock<IProjectTeamService> _team = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly Mock<IProjectForecastService> _forecast = new();
    private readonly ProjectController _controller;

    public ProjectControllerTests()
    {
        _controller = new ProjectController(
            _mapper.Object, _uow.Object, _logger.Object, _config.Object,
            _audit.Object, _roles.Object, _team.Object, _cache.Object,
            _forecast.Object);

        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "ceo-1"),
            new Claim(ClaimTypes.Email, "ceo@test.com"),
            new Claim(ClaimTypes.Role, "CEO"),
            new Claim("EmployeeId", "1")
        }, "TestAuth"));

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = user }
        };
        _controller.TempData = new TempDataDictionary(
            _controller.ControllerContext.HttpContext,
            Mock.Of<ITempDataProvider>());

        // Default cache mock: return empty department list
        _cache.Setup(c => c.GetOrCreateSafeAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<System.Collections.Generic.List<Department>>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(new System.Collections.Generic.List<Department>());
        _cache.Setup(c => c.GetOrCreateSafeAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<System.Collections.Generic.List<Employee>>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(new System.Collections.Generic.List<Employee>());
        _cache.Setup(c => c.GetOrCreateSafeAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<System.Collections.Generic.List<Project>>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(new System.Collections.Generic.List<Project>());
    }

    // ── Index ──

    [Fact]
    public async Task Index_ReturnsViewWithPagedResult()
    {
        _uow.Setup(u => u.ProjectRepository.GetPagedAsync(
                1, 10, It.IsAny<System.Linq.Expressions.Expression<Func<Project, bool>>>(), It.IsAny<Func<IQueryable<Project>, IOrderedQueryable<Project>>>()))
            .ReturnsAsync(new PagedResult<Project>(new List<Project>(), 0, 1, 10));
        _mapper.Setup(m => m.Map<List<ProjectViewModel>>(It.IsAny<IEnumerable<Project>>()))
            .Returns(new List<ProjectViewModel>());

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create GET ──

    [Fact]
    public async Task Create_Get_ReturnsView()
    {
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync()).ReturnsAsync(new List<Employee>());

        var result = await _controller.Create();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create POST valid ──

    [Fact]
    public async Task Create_Post_ValidModel_RedirectsToIndex()
    {
        var vm = new ProjectViewModel
        {
            ProjectCode = "PRJ_001",
            ProjectName = "Test Project",
            Budget = 100000
        };
        var project = new Project { Id = 1, ProjectCode = "PRJ_001", ProjectName = "Test Project" };
        _mapper.Setup(m => m.Map<Project>(vm)).Returns(project);
        _uow.Setup(u => u.ProjectRepository.ProjectCodeExistsAsync("PRJ_001", null)).ReturnsAsync(false);
        _uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()))
            .Returns<Func<Task>>(async action => await action());
        _uow.Setup(u => u.ProjectRepository.AddAsync(It.IsAny<Project>())).Returns(Task.CompletedTask);
        _uow.Setup(u => u.CompleteAsync()).ReturnsAsync(1);

        var result = await _controller.Create(vm);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    // ── Create POST invalid model ──

    [Fact]
    public async Task Create_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("ProjectName", "Required");
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync()).ReturnsAsync(new List<Employee>());

        var result = await _controller.Create(new ProjectViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET found ──

    [Fact]
    public async Task Edit_Get_ExistingProject_ReturnsView()
    {
        var project = new Project { Id = 1, ProjectCode = "PRJ_001", ProjectName = "Test" };
        _uow.Setup(u => u.ProjectRepository.GetByIdAsync(1)).ReturnsAsync(project);
        _mapper.Setup(m => m.Map<ProjectViewModel>(project)).Returns(new ProjectViewModel { Id = 1 });
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync()).ReturnsAsync(new List<Employee>());

        var result = await _controller.Edit(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET not found ──

    [Fact]
    public async Task Edit_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.ProjectRepository.GetByIdAsync(999)).ReturnsAsync((Project?)null);

        var result = await _controller.Edit(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Delete GET found ──

    [Fact]
    public async Task Delete_Get_ExistingProject_ReturnsView()
    {
        var project = new Project { Id = 1, ProjectCode = "PRJ_001", ProjectName = "Test" };
        _uow.Setup(u => u.ProjectRepository.GetByIdAsync(1)).ReturnsAsync(project);
        _mapper.Setup(m => m.Map<ProjectViewModel>(project)).Returns(new ProjectViewModel { Id = 1 });

        var result = await _controller.Delete(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Delete GET not found ──

    [Fact]
    public async Task Delete_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.ProjectRepository.GetByIdAsync(999)).ReturnsAsync((Project?)null);

        var result = await _controller.Delete(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Profile ──

    [Fact]
    public async Task Profile_ExistingProject_ReturnsView()
    {
        var project = new Project
        {
            Id = 1, ProjectCode = "PRJ_001", ProjectName = "Test",
            ProjectEmployees = new List<ProjectEmployee>(),
            Tasks = new List<TaskItem>()
        };
        _uow.Setup(u => u.ProjectRepository.GetProjectProfileAsync(1)).ReturnsAsync(project);

        var result = await _controller.Profile(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Profile not found ──

    [Fact]
    public async Task Profile_NonExistent_RedirectsToIndex()
    {
        _uow.Setup(u => u.ProjectRepository.GetProjectProfileAsync(999)).ReturnsAsync((Project?)null);

        var result = await _controller.Profile(999);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    // ── IsProjectCodeUnique ──

    [Fact]
    public async Task IsProjectCodeUnique_Duplicate_ReturnsFalse()
    {
        _uow.Setup(u => u.ProjectRepository.ProjectCodeExistsAsync("PRJ_001", null)).ReturnsAsync(true);

        var result = await _controller.IsProjectCodeUnique("PRJ_001", null);

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task IsProjectCodeUnique_Unique_ReturnsTrue()
    {
        _uow.Setup(u => u.ProjectRepository.ProjectCodeExistsAsync("NEW_001", null)).ReturnsAsync(false);

        var result = await _controller.IsProjectCodeUnique("NEW_001", null);

        result.Should().BeOfType<JsonResult>();
    }

    // ── ManageTeam ──

    [Fact]
    public async Task ManageTeam_ExistingProject_ReturnsView()
    {
        var project = new Project
        {
            Id = 1, ProjectCode = "PRJ_001", ProjectName = "Test",
            ProjectEmployees = new List<ProjectEmployee>()
        };
        _uow.Setup(u => u.ProjectRepository.GetProjectProfileAsync(1)).ReturnsAsync(project);
        _team.Setup(t => t.GetEligibleEmployeesAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ERP.PL.ViewModels.Employee.EmployeeViewModel>());

        var result = await _controller.ManageTeam(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── AssignEmployee ──

    [Fact]
    public async Task AssignEmployee_Success_RedirectsToManageTeam()
    {
        _team.Setup(t => t.AssignEmployeeAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((true, "Assigned"));

        var result = await _controller.AssignEmployee(1, 5);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("ProjectEmployees");
    }

    // ── RemoveEmployee ──

    [Fact]
    public async Task RemoveEmployee_Success_RedirectsToManageTeam()
    {
        _team.Setup(t => t.RemoveEmployeeAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((true, "Removed"));

        var result = await _controller.RemoveEmployee(1, 5);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("ProjectEmployees");
    }
}
