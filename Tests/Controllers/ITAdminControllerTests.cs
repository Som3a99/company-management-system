using AutoMapper;
using ERP.BLL.Common;
using ERP.BLL.Interfaces;
using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Security.Claims;
using Tests.Helpers;

namespace Tests.Controllers;

/// <summary>
/// Unit tests for ITAdminController — Dashboard and Password Reset Request management.
/// Uses InMemory database for context and mocks for Identity/service dependencies.
/// </summary>
public class ITAdminControllerTests : IDisposable
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<IMapper> _mapper = new();
    private readonly Mock<IAuditService> _audit = new();
    private readonly Mock<ILogger<ITAdminController>> _logger = new();
    private readonly Mock<ICacheService> _cache = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly IMemoryCache _memoryCache;
    private readonly ApplicationDbContext _context;
    private readonly ITAdminController _controller;

    public ITAdminControllerTests()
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

        _userManager.Setup(m => m.Users).Returns(new List<ApplicationUser>().AsAsyncQueryable());

        _controller = new ITAdminController(
            _context, _userManager.Object, _uow.Object, _audit.Object,
            _logger.Object, _mapper.Object, _cache.Object, _memoryCache,
            _notifications.Object, _email.Object);

        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "itadmin-1"),
            new Claim(ClaimTypes.Email, "itadmin@test.com"),
            new Claim(ClaimTypes.Role, "ITAdmin")
        }, "TestAuth"));

        var httpContext = new DefaultHttpContext { User = user };
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
    }

    public void Dispose()
    {
        _context.Dispose();
        _memoryCache.Dispose();
    }

    // ── Dashboard ──

    [Fact]
    public async Task Dashboard_NoResets_ReturnsView()
    {
        _cache.Setup(c => c.GetOrCreateSafeAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<ITAdminDashboardStats>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(new ITAdminDashboardStats { PendingResets = 0, ExpiredResets = 0, LockedAccounts = 0 });

        var result = await _controller.Dashboard();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Dashboard_WithPendingResets_SetsViewBag()
    {
        _cache.Setup(c => c.GetOrCreateSafeAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<ITAdminDashboardStats>>>(),
                It.IsAny<TimeSpan>()))
            .ReturnsAsync(new ITAdminDashboardStats { PendingResets = 5, ExpiredResets = 2, LockedAccounts = 1 });

        var result = await _controller.Dashboard() as ViewResult;

        result.Should().NotBeNull();
        ((int)_controller.ViewBag.PendingResets).Should().Be(5);
        ((int)_controller.ViewBag.ExpiredResets).Should().Be(2);
        ((int)_controller.ViewBag.LockedAccounts).Should().Be(1);
    }

    // ── PasswordResetRequests ──

    [Fact]
    public async Task PasswordResetRequests_DefaultFilter_ReturnsView()
    {
        var result = await _controller.PasswordResetRequests();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task PasswordResetRequests_PendingFilter_ReturnsView()
    {
        var result = await _controller.PasswordResetRequests(status: "pending");

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task PasswordResetRequests_DeniedFilter_ReturnsView()
    {
        var result = await _controller.PasswordResetRequests(status: "denied");

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task PasswordResetRequests_ApprovedFilter_ReturnsView()
    {
        var result = await _controller.PasswordResetRequests(status: "approved");

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task PasswordResetRequests_ExpiredFilter_ReturnsView()
    {
        var result = await _controller.PasswordResetRequests(status: "expired");

        result.Should().BeOfType<ViewResult>();
    }

    // ── PasswordResetRequests — with data ──

    [Fact]
    public async Task PasswordResetRequests_WithPendingData_ReturnsViewWithRequests()
    {
        _context.PasswordResetRequests.Add(new PasswordResetRequest
        {
            UserId = "u1",
            UserEmail = "user@test.com",
            TicketNumber = "TKT-001",
            Status = ResetStatus.Pending,
            RequestedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        await _context.SaveChangesAsync();

        var result = await _controller.PasswordResetRequests(status: "pending");

        result.Should().BeOfType<ViewResult>();
    }

    // ── ApproveReset ──

    [Fact]
    public async Task ApproveReset_NonExistentRequest_RedirectsWithError()
    {
        var result = await _controller.ApproveReset(999, "TempPass@1");

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("PasswordResetRequests");
    }

    // ── DenyReset ──

    [Fact]
    public async Task DenyReset_NonExistentRequest_RedirectsWithError()
    {
        var result = await _controller.DenyReset(999, "Not valid");

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("PasswordResetRequests");
    }

    // ── MarkExpiredRequests ──

    [Fact]
    public async Task MarkExpiredRequests_NoExpiredRequests_RedirectsToIndex()
    {
        var result = await _controller.MarkExpiredRequests();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("PasswordResetRequests");
    }

    [Fact]
    public async Task MarkExpiredRequests_WithExpiredRequests_MarksAndRedirects()
    {
        _context.PasswordResetRequests.Add(new PasswordResetRequest
        {
            UserId = "u1",
            UserEmail = "user@test.com",
            TicketNumber = "TKT-EXP-001",
            Status = ResetStatus.Pending,
            RequestedAt = DateTime.UtcNow.AddHours(-2),
            ExpiresAt = DateTime.UtcNow.AddHours(-1) // already expired
        });
        await _context.SaveChangesAsync();

        var result = await _controller.MarkExpiredRequests();

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("PasswordResetRequests");

        var updated = await _context.PasswordResetRequests.FirstAsync();
        updated.Status.Should().Be(ResetStatus.Expired);
    }
}
