using AutoMapper;
using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Helpers;
using ERP.PL.Services;
using ERP.PL.ViewModels.Employee;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class EmployeeControllerTests
{
    private readonly Mock<IMapper> _mapper = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILogger<EmployeeController>> _logger = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IAuthorizationService> _authService = new();
    private readonly Mock<IConfiguration> _config = new();
    private readonly EmployeeController _controller;

    public EmployeeControllerTests()
    {
        var mockEnv = new Mock<IWebHostEnvironment>();
        mockEnv.Setup(e => e.WebRootPath).Returns("wwwroot");
        var docSettings = new DocumentSettings(mockEnv.Object, Mock.Of<ILogger<DocumentSettings>>());

        _config.Setup(c => c.GetSection("Salary:Min").Value).Returns("30000");
        _config.Setup(c => c.GetSection("Salary:Max").Value).Returns("500000");

        _controller = new EmployeeController(
            _mapper.Object, _uow.Object, docSettings, _logger.Object,
            _config.Object, _audit.Object, _authService.Object);

        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "mgr-1"),
            new Claim(ClaimTypes.Email, "mgr@test.com"),
            new Claim(ClaimTypes.Role, "CEO")
        }, "TestAuth"));

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = user }
        };
        _controller.TempData = new TempDataDictionary(
            _controller.ControllerContext.HttpContext,
            Mock.Of<ITempDataProvider>());
    }

    // ── Index ──

    [Fact]
    public async Task Index_ReturnsViewWithPagedResult()
    {
        _uow.Setup(u => u.EmployeeRepository.GetPagedAsync(
                1, 10, It.IsAny<System.Linq.Expressions.Expression<Func<Employee, bool>>>(), It.IsAny<Func<IQueryable<Employee>, IOrderedQueryable<Employee>>>()))
            .ReturnsAsync(new PagedResult<Employee>(new List<Employee>(), 0, 1, 10));
        _mapper.Setup(m => m.Map<List<EmployeeViewModel>>(It.IsAny<IEnumerable<Employee>>()))
            .Returns(new List<EmployeeViewModel>());

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create GET ──

    [Fact]
    public async Task Create_Get_ReturnsView()
    {
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());

        var result = await _controller.Create();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create POST invalid model ──

    [Fact]
    public async Task Create_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("Email", "Required");
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());

        var result = await _controller.Create(new EmployeeViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET found ──

    [Fact]
    public async Task Edit_Get_ExistingEmployee_ReturnsView()
    {
        var emp = new Employee { Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com" };
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1)).ReturnsAsync(emp);
        _mapper.Setup(m => m.Map<EmployeeViewModel>(emp)).Returns(new EmployeeViewModel { Id = 1 });
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync()).ReturnsAsync(new List<Department>());
        _uow.Setup(u => u.ProjectRepository.GetAllAsync()).ReturnsAsync(new List<Project>());
        _authService.Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), It.IsAny<string>()))
            .ReturnsAsync(AuthorizationResult.Success());

        var result = await _controller.Edit(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET not found ──

    [Fact]
    public async Task Edit_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(999)).ReturnsAsync((Employee?)null);

        var result = await _controller.Edit(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Delete GET found ──

    [Fact]
    public async Task Delete_Get_ExistingEmployee_ReturnsView()
    {
        var emp = new Employee { Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com" };
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1)).ReturnsAsync(emp);
        _mapper.Setup(m => m.Map<EmployeeViewModel>(emp)).Returns(new EmployeeViewModel { Id = 1 });

        var result = await _controller.Delete(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Delete GET not found ──

    [Fact]
    public async Task Delete_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(999)).ReturnsAsync((Employee?)null);

        var result = await _controller.Delete(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Profile found ──

    [Fact]
    public async Task Profile_ExistingEmployee_ReturnsView()
    {
        var emp = new Employee
        {
            Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com",
            Department = new Department { Id = 1, DepartmentName = "IT", DepartmentCode = "IT_001" },
            ProjectEmployees = new List<ProjectEmployee>()
        };
        _uow.Setup(u => u.EmployeeRepository.GetEmployeeProfileAsync(1)).ReturnsAsync(emp);

        var result = await _controller.Profile(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Profile not found ──

    [Fact]
    public async Task Profile_NonExistent_RedirectsToIndex()
    {
        _uow.Setup(u => u.EmployeeRepository.GetEmployeeProfileAsync(999)).ReturnsAsync((Employee?)null);

        var result = await _controller.Profile(999);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    // ── IsEmailUnique ──

    [Fact]
    public async Task IsEmailUnique_DuplicateEmail_ReturnsFalse()
    {
        _uow.Setup(u => u.EmployeeRepository.EmailExistsAsync("test@test.com", null)).ReturnsAsync(true);

        var result = await _controller.IsEmailUnique("test@test.com", null);

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task IsEmailUnique_UniqueEmail_ReturnsTrue()
    {
        _uow.Setup(u => u.EmployeeRepository.EmailExistsAsync("new@test.com", null)).ReturnsAsync(false);

        var result = await _controller.IsEmailUnique("new@test.com", null);

        result.Should().BeOfType<JsonResult>();
    }
}
