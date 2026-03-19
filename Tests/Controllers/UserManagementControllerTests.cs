using AutoMapper;
using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Services;
using ERP.PL.ViewModels.UserManagement;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class UserManagementControllerTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<IMapper> _mapper = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<IRoleManagementService> _roles = new();
    private readonly Mock<ILogger<UserManagementController>> _logger = new();
    private readonly Mock<SignInManager<ApplicationUser>> _signInManager;
    private readonly Mock<ICacheService> _cache = new();
    private readonly UserManagementController _controller;

    public UserManagementControllerTests()
    {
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

        var contextAccessor = new Mock<IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>();
        _signInManager = new Mock<SignInManager<ApplicationUser>>(
            _userManager.Object,
            contextAccessor.Object,
            claimsFactory.Object,
            new Mock<IOptions<IdentityOptions>>().Object,
            new Mock<ILogger<SignInManager<ApplicationUser>>>().Object,
            new Mock<IAuthenticationSchemeProvider>().Object,
            new Mock<IUserConfirmation<ApplicationUser>>().Object);

        _controller = new UserManagementController(
            _uow.Object, _userManager.Object, _mapper.Object,
            _audit.Object, _roles.Object, _logger.Object,
            _signInManager.Object, _cache.Object);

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
    public async Task Index_ReturnsViewWithPagedResult()
    {
        var users = new List<ApplicationUser>
        {
            new() { Id = "u1", Email = "test@test.com", UserName = "test@test.com", CreatedAt = DateTime.UtcNow }
        }.AsQueryable();

        _userManager.Setup(m => m.Users).Returns(users);
        _userManager.Setup(m => m.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<string> { "Employee" });

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    // ── EmployeesWithoutAccounts ──

    [Fact]
    public async Task EmployeesWithoutAccounts_ReturnsView()
    {
        _uow.Setup(u => u.EmployeeRepository.GetAllAsync())
            .ReturnsAsync(new List<Employee>
            {
                new() { Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com", Position = "Dev" }
            });
        _userManager.Setup(m => m.Users)
            .Returns(new List<ApplicationUser>().AsQueryable());

        var result = await _controller.EmployeesWithoutAccounts();

        result.Should().BeOfType<ViewResult>();
    }

    // ── CreateAccount GET ──

    [Fact]
    public async Task CreateAccount_Get_ExistingEmployee_ReturnsView()
    {
        var emp = new Employee
        {
            Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com",
            Position = "Dev", Department = new Department { DepartmentName = "IT" }
        };
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1)).ReturnsAsync(emp);
        _userManager.Setup(m => m.FindByEmailAsync("john@test.com")).ReturnsAsync((ApplicationUser?)null);

        var result = await _controller.CreateAccount(1);

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task CreateAccount_Get_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(999)).ReturnsAsync((Employee?)null);

        var result = await _controller.CreateAccount(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task CreateAccount_Get_ExistingAccount_RedirectsWithError()
    {
        var emp = new Employee { Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com", Position = "Dev" };
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1)).ReturnsAsync(emp);
        _userManager.Setup(m => m.FindByEmailAsync("john@test.com"))
            .ReturnsAsync(new ApplicationUser { Id = "existing", Email = "john@test.com" });

        var result = await _controller.CreateAccount(1);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("EmployeesWithoutAccounts");
    }

    // ── CreateAccount POST ──

    [Fact]
    public async Task CreateAccount_Post_NotConfirmed_Redirects()
    {
        var result = await _controller.CreateAccount(1, false, new List<string> { "Employee" });

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("CreateAccount");
    }

    [Fact]
    public async Task CreateAccount_Post_NoRoles_Redirects()
    {
        var result = await _controller.CreateAccount(1, true, new List<string>());

        result.Should().BeOfType<RedirectToActionResult>();
    }

    // ── AccountCreated ──

    [Fact]
    public async Task AccountCreated_ExistingEmployee_ReturnsView()
    {
        var emp = new Employee
        {
            Id = 1, FirstName = "John", LastName = "Doe", Email = "john@test.com", Position = "Dev"
        };
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1)).ReturnsAsync(emp);
        _userManager.Setup(m => m.FindByEmailAsync("john@test.com"))
            .ReturnsAsync(new ApplicationUser { Id = "u1", Email = "john@test.com" });
        _userManager.Setup(m => m.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<string> { "Employee" });

        var result = await _controller.AccountCreated(1);

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task AccountCreated_NonExistent_ReturnsNotFound()
    {
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(999)).ReturnsAsync((Employee?)null);

        var result = await _controller.AccountCreated(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── ToggleAccountStatus ──

    [Fact]
    public async Task ToggleAccountStatus_ExistingUser_Toggles()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "test@test.com", IsActive = true };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _controller.ToggleAccountStatus("u1");

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
        appUser.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task ToggleAccountStatus_NonExistentUser_ReturnsNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("bad")).ReturnsAsync((ApplicationUser?)null);

        var result = await _controller.ToggleAccountStatus("bad");

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── ChangeRole GET ──

    [Fact]
    public async Task ChangeRole_Get_NonCEOUser_ReturnsView()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "test@test.com", EmployeeId = 1 };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.Setup(m => m.GetRolesAsync(appUser)).ReturnsAsync(new List<string> { "Employee" });
        _uow.Setup(u => u.EmployeeRepository.GetByIdAsync(1))
            .ReturnsAsync(new Employee { Id = 1, FirstName = "John", LastName = "Doe" });

        var result = await _controller.ChangeRole("u1");

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task ChangeRole_Get_CEOUser_RedirectsToIndex()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "ceo@test.com" };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.Setup(m => m.GetRolesAsync(appUser)).ReturnsAsync(new List<string> { "CEO" });

        var result = await _controller.ChangeRole("u1");

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    [Fact]
    public async Task ChangeRole_Get_NonExistentUser_ReturnsNotFound()
    {
        _userManager.Setup(m => m.FindByIdAsync("bad")).ReturnsAsync((ApplicationUser?)null);

        var result = await _controller.ChangeRole("bad");

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── ChangeRole POST ──

    [Fact]
    public async Task ChangeRole_Post_ValidRoles_RedirectsToIndex()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "test@test.com" };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.SetupSequence(m => m.GetRolesAsync(appUser))
            .ReturnsAsync(new List<string> { "Employee" })
            .ReturnsAsync(new List<string> { "Employee", "ProjectManager" });
        _userManager.Setup(m => m.AddToRoleAsync(appUser, It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.UpdateSecurityStampAsync(appUser))
            .ReturnsAsync(IdentityResult.Success);
        _cache.Setup(c => c.RemoveAsync($"{CacheKeys.UserClaimsPrefix}u1:claims"))
            .Returns(Task.CompletedTask);

        var vm = new ChangeRoleViewModel
        {
            UserId = "u1",
            SelectedRoles = new List<string> { "Employee", "ProjectManager" }
        };

        var result = await _controller.ChangeRole(vm);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
    }

    [Fact]
    public async Task ChangeRole_Post_EmployeeToDepartmentManager_UpdatesRolesAndInvalidatesClaims()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "test@test.com" };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.SetupSequence(m => m.GetRolesAsync(appUser))
            .ReturnsAsync(new List<string> { "Employee" })
            .ReturnsAsync(new List<string> { "DepartmentManager" });
        _userManager.Setup(m => m.RemoveFromRoleAsync(appUser, "Employee"))
            .ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.AddToRoleAsync(appUser, "DepartmentManager"))
            .ReturnsAsync(IdentityResult.Success);
        _userManager.Setup(m => m.UpdateSecurityStampAsync(appUser))
            .ReturnsAsync(IdentityResult.Success);
        _cache.Setup(c => c.RemoveAsync($"{CacheKeys.UserClaimsPrefix}u1:claims"))
            .Returns(Task.CompletedTask);

        var vm = new ChangeRoleViewModel
        {
            UserId = "u1",
            SelectedRoles = new List<string> { "DepartmentManager" }
        };

        var result = await _controller.ChangeRole(vm);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
        _userManager.Verify(m => m.RemoveFromRoleAsync(appUser, "Employee"), Times.Once);
        _userManager.Verify(m => m.AddToRoleAsync(appUser, "DepartmentManager"), Times.Once);
        _cache.Verify(c => c.RemoveAsync($"{CacheKeys.UserClaimsPrefix}u1:claims"), Times.Once);
    }

    [Fact]
    public async Task ChangeRole_Post_NoRoles_Redirects()
    {
        var appUser = new ApplicationUser { Id = "u1", Email = "test@test.com" };
        _userManager.Setup(m => m.FindByIdAsync("u1")).ReturnsAsync(appUser);
        _userManager.Setup(m => m.GetRolesAsync(appUser)).ReturnsAsync(new List<string> { "Employee" });

        var vm = new ChangeRoleViewModel
        {
            UserId = "u1",
            SelectedRoles = new List<string>()
        };

        var result = await _controller.ChangeRole(vm);

        result.Should().BeOfType<RedirectToActionResult>();
    }
}
