using ERP.BLL.Interfaces;
using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Helpers;
using ERP.PL.Services;
using ERP.PL.ViewModels.Account;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

/// <summary>
/// Unit tests for AccountController — Login, Logout, AccessDenied, Profile, ChangePassword, ForgotPassword.
/// Dependencies on SignInManager/UserManager/ApplicationDbContext are mocked.
/// </summary>
public class AccountControllerTests : IDisposable
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<SignInManager<ApplicationUser>> _signInManager;
    private readonly Mock<ILogger<AccountController>> _logger = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly ApplicationDbContext _context;
    private readonly AccountController _controller;

    public AccountControllerTests()
    {
        // ── InMemory DB ──
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new ApplicationDbContext(options);

        // ── UserManager mock ──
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

        // ── SignInManager mock ──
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

        var mockEnv = new Mock<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
        mockEnv.Setup(e => e.WebRootPath).Returns("wwwroot");
        var docSettings = new DocumentSettings(mockEnv.Object, Mock.Of<ILogger<DocumentSettings>>());

        _controller = new AccountController(
            _signInManager.Object,
            _userManager.Object,
            _logger.Object,
            _audit.Object,
            _context,
            docSettings,
            _cache.Object,
            _notifications.Object,
            _email.Object);

        var httpContext = new DefaultHttpContext();
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
    }

    public void Dispose() => _context.Dispose();

    // ── Login GET ──

    [Fact]
    public void Login_Get_ReturnsView()
    {
        var result = _controller.Login();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public void Login_Get_SetsReturnUrlInViewData()
    {
        var result = _controller.Login("/Dashboard") as ViewResult;

        _controller.ViewData["ReturnUrl"].Should().Be("/Dashboard");
    }

    // ── Login POST — model validation ──

    [Fact]
    public async Task Login_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("Email", "Required");

        var result = await _controller.Login(new LoginViewModel(), null);

        result.Should().BeOfType<ViewResult>();
    }

    // ── Login POST — user not found ──

    [Fact]
    public async Task Login_Post_UserNotFound_ReturnsViewWithError()
    {
        _userManager.Setup(m => m.FindByEmailAsync("notfound@test.com"))
            .ReturnsAsync((ApplicationUser?)null);

        var model = new LoginViewModel { Email = "notfound@test.com", Password = "Test@123456" };
        var result = await _controller.Login(model, null);

        result.Should().BeOfType<ViewResult>();
        _controller.ModelState.IsValid.Should().BeFalse();
    }

    // ── Login POST — inactive user ──

    [Fact]
    public async Task Login_Post_InactiveUser_ReturnsViewWithError()
    {
        var user = new ApplicationUser
        {
            Id = "u1", Email = "inactive@test.com", UserName = "inactive@test.com", IsActive = false
        };
        _userManager.Setup(m => m.FindByEmailAsync("inactive@test.com")).ReturnsAsync(user);

        var model = new LoginViewModel { Email = "inactive@test.com", Password = "Test@123456" };
        var result = await _controller.Login(model, null);

        result.Should().BeOfType<ViewResult>();
        _controller.ModelState.IsValid.Should().BeFalse();
    }

    // ── AccessDenied ──

    [Fact]
    public void AccessDenied_ReturnsView()
    {
        var result = _controller.AccessDenied();

        result.Should().BeOfType<ViewResult>();
    }

    // ── ChangePassword GET ──

    [Fact]
    public void ChangePassword_Get_ReturnsView()
    {
        var result = _controller.ChangePassword();

        result.Should().BeOfType<ViewResult>();
    }

    // ── ForgotPassword GET ──

    [Fact]
    public void ForgotPassword_Get_ReturnsView()
    {
        var result = _controller.ForgotPassword();

        result.Should().BeOfType<ViewResult>();
    }

    // ── ForgotPassword POST — invalid model ──

    [Fact]
    public async Task ForgotPassword_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("Email", "Required");

        var result = await _controller.ForgotPassword(new ForgotPasswordViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── ForgotPassword POST — user not found yields confirmation (no enumeration) ──

    [Fact]
    public async Task ForgotPassword_Post_UserNotFound_ShowsConfirmation()
    {
        _userManager.Setup(m => m.FindByEmailAsync("ghost@test.com"))
            .ReturnsAsync((ApplicationUser?)null);

        var model = new ForgotPasswordViewModel { Email = "ghost@test.com" };
        var result = await _controller.ForgotPassword(model);

        // Anti-enumeration: should show confirmation even when user not found
        result.Should().BeOfType<ViewResult>()
            .Which.ViewName.Should().Be("ForgotPasswordConfirmation");
    }

    // ── ResetPasswordByAdmin GET ──

    [Fact]
    public void ResetPasswordByAdmin_Get_ReturnsView()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "itadmin-1"),
            new Claim(ClaimTypes.Role, "ITAdmin")
        }, "TestAuth"));
        _controller.ControllerContext.HttpContext.User = user;

        var result = _controller.ResetPasswordByAdmin();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Profile GET — unauthenticated redirects ──

    [Fact]
    public async Task Profile_Get_UserNotFound_Redirects()
    {
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _controller.Profile();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Login");
    }

    // ── ChangePassword POST — invalid model ──

    [Fact]
    public async Task ChangePassword_Post_InvalidModel_ReturnsView()
    {
        _controller.ModelState.AddModelError("CurrentPassword", "Required");

        var result = await _controller.ChangePassword(new ChangePasswordViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── ChangePassword POST — user not found ──

    [Fact]
    public async Task ChangePassword_Post_UserNotFound_Redirects()
    {
        _userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync((ApplicationUser?)null);

        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "Old@123456",
            NewPassword = "New@123456!",
            ConfirmPassword = "New@123456!"
        };

        var result = await _controller.ChangePassword(model);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Login");
    }
}
