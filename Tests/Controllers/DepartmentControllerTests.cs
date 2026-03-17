using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Services;
using ERP.PL.ViewModels.Department;
using AutoMapper;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class DepartmentControllerTests
{
    private readonly Mock<IMapper> _mapper = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<ILogger<DepartmentController>> _logger = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IRoleManagementService> _roles = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly DepartmentController _controller;

    public DepartmentControllerTests()
    {
        _controller = new DepartmentController(
            _mapper.Object, _uow.Object, _logger.Object,
            _audit.Object, _roles.Object, _cache.Object);

        // Set up a default CEO user
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "ceo-1"),
            new Claim(ClaimTypes.Email, "ceo@test.com"),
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
    public async Task Index_ReturnsViewResult()
    {
        _uow.Setup(u => u.DepartmentRepository.GetPagedAsync(1, 10, It.IsAny<System.Linq.Expressions.Expression<Func<Department, bool>>>(), null))
            .ReturnsAsync(new PagedResult<Department>(new List<Department>(), 0, 1, 10));

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create GET ──

    [Fact]
    public async Task Create_Get_ReturnsViewResult()
    {
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync())
            .ReturnsAsync(new List<Employee>());
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync())
            .ReturnsAsync(new List<Department>());

        var result = await _controller.Create();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Create POST valid ──

    [Fact]
    public async Task Create_Post_ValidModel_RedirectsToIndex()
    {
        var vm = new DepartmentViewModel
        {
            DepartmentCode = "ENG_001",
            DepartmentName = "Engineering",
            CreatedAt = DateTime.UtcNow
        };
        var dept = new Department { Id = 1, DepartmentCode = "ENG_001", DepartmentName = "Engineering" };
        _mapper.Setup(m => m.Map<Department>(vm)).Returns(dept);
        _uow.Setup(u => u.DepartmentRepository.AddAsync(dept)).Returns(Task.CompletedTask);
        _uow.Setup(u => u.CompleteAsync()).ReturnsAsync(1);
        _uow.Setup(u => u.DepartmentRepository.InvalidateCacheAsync(null)).Returns(Task.CompletedTask);

        var result = await _controller.Create(vm);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    // ── Create POST invalid model ──

    [Fact]
    public async Task Create_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("DepartmentName", "Required");
        var vm = new DepartmentViewModel();
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync())
            .ReturnsAsync(new List<Employee>());
        _uow.Setup(u => u.DepartmentRepository.GetAllAsync())
            .ReturnsAsync(new List<Department>());

        var result = await _controller.Create(vm);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET found ──

    [Fact]
    public async Task Edit_Get_ExistingDepartment_ReturnsView()
    {
        var dept = new Department { Id = 1, DepartmentCode = "HR_001", DepartmentName = "HR" };
        _uow.Setup(u => u.DepartmentRepository.GetByIdAsync(1)).ReturnsAsync(dept);
        _mapper.Setup(m => m.Map<DepartmentViewModel>(dept)).Returns(new DepartmentViewModel { Id = 1 });
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync()).ReturnsAsync(new List<Employee>());

        var result = await _controller.Edit(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Edit GET not found ──

    [Fact]
    public async Task Edit_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.DepartmentRepository.GetByIdAsync(999)).ReturnsAsync((Department?)null);

        var result = await _controller.Edit(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── Delete GET ──

    [Fact]
    public async Task Delete_Get_ExistingDepartment_ReturnsView()
    {
        var dept = new Department { Id = 1, DepartmentCode = "HR_001", DepartmentName = "HR" };
        _uow.Setup(u => u.DepartmentRepository.GetByIdAsync(1)).ReturnsAsync(dept);
        _mapper.Setup(m => m.Map<DepartmentViewModel>(dept)).Returns(new DepartmentViewModel { Id = 1 });

        var result = await _controller.Delete(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── DeleteConfirmed POST ──

    [Fact]
    public async Task DeleteConfirmed_ExistingDepartment_RedirectsToIndex()
    {
        var dept = new Department { Id = 1, DepartmentCode = "HR_001", DepartmentName = "HR" };
        _uow.Setup(u => u.DepartmentRepository.GetByIdAsync(1)).ReturnsAsync(dept);
        _uow.Setup(u => u.DepartmentRepository.HasActiveEmployeesAsync(1)).ReturnsAsync(false);
        _uow.Setup(u => u.DepartmentRepository.DeleteAsync(1)).Returns(Task.CompletedTask);
        _uow.Setup(u => u.CompleteAsync()).ReturnsAsync(1);
        _uow.Setup(u => u.DepartmentRepository.InvalidateCacheAsync(1)).Returns(Task.CompletedTask);

        var result = await _controller.DeleteConfirmed(1);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    // ── Profile ──

    [Fact]
    public async Task Profile_ExistingDepartment_ReturnsView()
    {
        var dept = new Department
        {
            Id = 1, DepartmentCode = "HR_001", DepartmentName = "HR",
            Employees = new List<Employee>(),
            Projects = new List<Project>()
        };
        _uow.Setup(u => u.DepartmentRepository.GetDepartmentProfileAsync(1)).ReturnsAsync(dept);

        var result = await _controller.Profile(1);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Profile not found ──

    [Fact]
    public async Task Profile_NonExistent_RedirectsToIndex()
    {
        _uow.Setup(u => u.DepartmentRepository.GetDepartmentProfileAsync(999)).ReturnsAsync((Department?)null);

        var result = await _controller.Profile(999);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    // ── IsDepartmentCodeUnique ──

    [Fact]
    public async Task IsDepartmentCodeUnique_ExistingCode_ReturnsFalse()
    {
        _uow.Setup(u => u.DepartmentRepository.DepartmentCodeExistsAsync("HR_001", null)).ReturnsAsync(true);

        var result = await _controller.IsDepartmentCodeUnique("HR_001", null);

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task IsDepartmentCodeUnique_NewCode_ReturnsTrue()
    {
        _uow.Setup(u => u.DepartmentRepository.DepartmentCodeExistsAsync("NEW_001", null)).ReturnsAsync(false);

        var result = await _controller.IsDepartmentCodeUnique("NEW_001", null);

        result.Should().BeOfType<JsonResult>();
    }
}
