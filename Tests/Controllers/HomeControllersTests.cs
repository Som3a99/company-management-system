using ERP.BLL.DTOs;
using ERP.BLL.Interfaces;
using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

/// <summary>
/// Unit tests for EmployeeHomeController, ManagerHomeController, and ITAdminHomeController.
/// These controllers interact directly with ApplicationDbContext, so an InMemory database is used.
/// UserManager is mocked to control GetUserAsync results.
/// </summary>
public class HomeControllersTests : IDisposable
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<INotificationService> _notificationService = new();
    private readonly Mock<ITaskRiskService> _taskRiskService = new();
    private readonly Mock<IAuditAnomalyService> _anomalyService = new();
    private readonly IMemoryCache _memoryCache;
    private readonly ApplicationDbContext _context;

    public HomeControllersTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new ApplicationDbContext(options);
        _memoryCache = new MemoryCache(new MemoryCacheOptions());

        var userStore = new Mock<IUserStore<ApplicationUser>>();
        _userManager = new Mock<UserManager<ApplicationUser>>(
            userStore.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<IPasswordHasher<ApplicationUser>>().Object,
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new Mock<ILookupNormalizer>().Object,
            new Mock<IdentityErrorDescriber>().Object,
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<UserManager<ApplicationUser>>>().Object);

        _userManager.Setup(m => m.Users).Returns(new List<ApplicationUser>().AsQueryable());
    }

    public void Dispose()
    {
        _context.Dispose();
        _memoryCache.Dispose();
    }

    private static ControllerContext MakeControllerContext(string userId, string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, $"{userId}@test.com"),
            new(ClaimTypes.Role, role)
        };
        return new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
            }
        };
    }

    // ═══════════════════════════════════════════════════
    //  EmployeeHomeController
    // ═══════════════════════════════════════════════════

    private EmployeeHomeController CreateEmployeeHomeController()
    {
        return new EmployeeHomeController(
            Mock.Of<ILogger<EmployeeHomeController>>(),
            _context,
            _userManager.Object,
            _notificationService.Object);
    }

    [Fact]
    public async Task EmployeeHome_Index_UserNotFound_RedirectsToLogin()
    {
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var controller = CreateEmployeeHomeController();
        controller.ControllerContext = MakeControllerContext("emp-1", "Employee");

        var result = await controller.Index();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Login");
    }

    [Fact]
    public async Task EmployeeHome_Index_AuthenticatedUserWithoutEmployee_ReturnsView()
    {
        var user = new ApplicationUser { Id = "emp-1", UserName = "emp@test.com", IsActive = true };
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _notificationService.Setup(s => s.GetForUserAsync("emp-1", It.IsAny<int>(), false))
            .ReturnsAsync(new List<AppNotification>());

        var controller = CreateEmployeeHomeController();
        controller.ControllerContext = MakeControllerContext("emp-1", "Employee");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task EmployeeHome_Index_AuthenticatedUserWithEmployee_ReturnsView()
    {
        var user = new ApplicationUser { Id = "emp-2", UserName = "emp2@test.com", IsActive = true };

        // Seed department and employee
        var dept = new Department
        {
            DepartmentCode = "IT_001",
            DepartmentName = "IT",
            CreatedAt = DateTime.UtcNow
        };
        _context.Departments.Add(dept);
        await _context.SaveChangesAsync();

        var employee = new Employee
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "john@test.com",
            Position = "Developer",
            HireDate = DateTime.UtcNow.AddYears(-1),
            ApplicationUserId = "emp-2",
            DepartmentId = dept.Id,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            ImageUrl = "images/default-male.png",
            PhoneNumber = "01000000000",
            ProjectEmployees = new List<ProjectEmployee>()
        };
        _context.Employees.Add(employee);
        await _context.SaveChangesAsync();

        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _notificationService.Setup(s => s.GetForUserAsync("emp-2", It.IsAny<int>(), false))
            .ReturnsAsync(new List<AppNotification>());
        _notificationService.Setup(s => s.GetUnreadCountAsync("emp-2")).ReturnsAsync(0);

        var controller = CreateEmployeeHomeController();
        controller.ControllerContext = MakeControllerContext("emp-2", "Employee");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ═══════════════════════════════════════════════════
    //  ManagerHomeController
    // ═══════════════════════════════════════════════════

    private ManagerHomeController CreateManagerHomeController()
    {
        return new ManagerHomeController(
            Mock.Of<ILogger<ManagerHomeController>>(),
            _context,
            _userManager.Object,
            _taskRiskService.Object);
    }

    [Fact]
    public async Task ManagerHome_Index_UserNotFound_RedirectsToLogin()
    {
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var controller = CreateManagerHomeController();
        controller.ControllerContext = MakeControllerContext("mgr-1", "DepartmentManager");

        var result = await controller.Index();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Login");
    }

    [Fact]
    public async Task ManagerHome_Index_AuthenticatedManager_ReturnsView()
    {
        var user = new ApplicationUser { Id = "mgr-1", UserName = "mgr@test.com", IsActive = true };
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(new List<string> { "DepartmentManager" });

        var controller = CreateManagerHomeController();
        controller.ControllerContext = MakeControllerContext("mgr-1", "DepartmentManager");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task ManagerHome_Index_ManagerWithDepartment_ReturnsViewWithData()
    {
        var user = new ApplicationUser { Id = "mgr-2", UserName = "mgr2@test.com", IsActive = true };
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(m => m.GetRolesAsync(user)).ReturnsAsync(new List<string> { "DepartmentManager" });

        // Seed department
        var dept = new Department
        {
            DepartmentCode = "HR_001",
            DepartmentName = "HR",
            CreatedAt = DateTime.UtcNow
        };
        _context.Departments.Add(dept);
        await _context.SaveChangesAsync();

        // Seed managed department and employee
        var managedDept = new Department
        {
            DepartmentCode = "MGD_001",
            DepartmentName = "Managed",
            CreatedAt = DateTime.UtcNow
        };
        _context.Departments.Add(managedDept);
        await _context.SaveChangesAsync();

        var employee = new Employee
        {
            FirstName = "Manager",
            LastName = "User",
            Email = "mgr2@test.com",
            Position = "Manager",
            HireDate = DateTime.UtcNow.AddYears(-2),
            ApplicationUserId = "mgr-2",
            DepartmentId = dept.Id,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            ImageUrl = "images/default-male.png",
            PhoneNumber = "01000000001"
        };
        _context.Employees.Add(employee);
        await _context.SaveChangesAsync();

        // Set managed department relationship (FK is on Department side)
        managedDept.ManagerId = employee.Id;
        _context.Departments.Update(managedDept);
        await _context.SaveChangesAsync();

        _taskRiskService.Setup(s => s.CalculateRisk(It.IsAny<TaskItem>()))
            .Returns(new TaskRiskResult { Score = 0, Level = "Low" });

        var controller = CreateManagerHomeController();
        controller.ControllerContext = MakeControllerContext("mgr-2", "DepartmentManager");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ═══════════════════════════════════════════════════
    //  ITAdminHomeController
    // ═══════════════════════════════════════════════════

    private ITAdminHomeController CreateITAdminHomeController()
    {
        return new ITAdminHomeController(
            Mock.Of<ILogger<ITAdminHomeController>>(),
            _context,
            _userManager.Object,
            _anomalyService.Object,
            _memoryCache);
    }

    [Fact]
    public async Task ITAdminHome_Index_UserNotFound_RedirectsToLogin()
    {
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var controller = CreateITAdminHomeController();
        controller.ControllerContext = MakeControllerContext("it-1", "ITAdmin");

        var result = await controller.Index();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Login");
    }

    [Fact]
    public async Task ITAdminHome_Index_AuthenticatedITAdmin_ReturnsView()
    {
        var user = new ApplicationUser { Id = "it-1", UserName = "it@test.com", IsActive = true };
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(m => m.Users).Returns(new List<ApplicationUser> { user }.AsQueryable());
        _anomalyService.Setup(s => s.DetectAnomaliesAsync(It.IsAny<int>())).ReturnsAsync(new List<AuditAnomalyFlag>());

        var controller = CreateITAdminHomeController();
        controller.ControllerContext = MakeControllerContext("it-1", "ITAdmin");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task ITAdminHome_Index_WithAuditLogs_ReturnsView()
    {
        var user = new ApplicationUser { Id = "it-2", UserName = "it2@test.com", IsActive = true };
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _userManager.Setup(m => m.Users).Returns(new List<ApplicationUser> { user }.AsQueryable());

        // Seed some audit logs
        _context.AuditLogs.AddRange(
            new AuditLog { UserId = "u1", UserEmail = "u1@test.com", Action = "Login", ResourceType = "Account", Succeeded = true, Timestamp = DateTime.UtcNow.AddHours(-1) },
            new AuditLog { UserId = "u2", UserEmail = "u2@test.com", Action = "Login.Failed", ResourceType = "Account", Succeeded = false, Timestamp = DateTime.UtcNow.AddHours(-2) }
        );
        await _context.SaveChangesAsync();

        _anomalyService.Setup(s => s.DetectAnomaliesAsync(It.IsAny<int>())).ReturnsAsync(new List<AuditAnomalyFlag>());

        var controller = CreateITAdminHomeController();
        controller.ControllerContext = MakeControllerContext("it-2", "ITAdmin");

        var result = await controller.Index();

        result.Should().BeOfType<ViewResult>();
    }
}
