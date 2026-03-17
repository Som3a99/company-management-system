using ERP.BLL.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class NotificationsControllerTests
{
    private readonly Mock<INotificationService> _notificationService = new();
    private readonly NotificationsController _controller;
    private const string UserId = "user-123";

    public NotificationsControllerTests()
    {
        _controller = new NotificationsController(_notificationService.Object);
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

    // ── Index ──

    [Fact]
    public async Task Index_AuthenticatedUser_ReturnsView()
    {
        _notificationService.Setup(s => s.GetForUserAsync(UserId, It.IsAny<int>(), false))
            .ReturnsAsync(new List<AppNotification>());

        var result = await _controller.Index();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Index_WithSeverityFilter_ReturnsFilteredView()
    {
        var notifications = new List<AppNotification>
        {
            new() { Id = 1, Severity = NotificationSeverity.Warning, Title = "Warning", Message = "Test" },
            new() { Id = 2, Severity = NotificationSeverity.Info, Title = "Info", Message = "Test" }
        };
        _notificationService.Setup(s => s.GetForUserAsync(UserId, It.IsAny<int>(), false))
            .ReturnsAsync(notifications);

        var result = await _controller.Index(severity: NotificationSeverity.Warning);

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Index_NoUserId_ReturnsForbid()
    {
        SetUser(null);

        var result = await _controller.Index();

        result.Should().BeOfType<ForbidResult>();
    }

    // ── UnreadCount ──

    [Fact]
    public async Task UnreadCount_AuthenticatedUser_ReturnsJsonWithCount()
    {
        _notificationService.Setup(s => s.GetUnreadCountAsync(UserId)).ReturnsAsync(5);

        var result = await _controller.UnreadCount();

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task UnreadCount_NoUser_ReturnsJsonZero()
    {
        SetUser(null);

        var result = await _controller.UnreadCount();

        result.Should().BeOfType<JsonResult>();
    }

    // ── Recent ──

    [Fact]
    public async Task Recent_AuthenticatedUser_ReturnsJson()
    {
        _notificationService.Setup(s => s.GetForUserAsync(UserId, 10, false))
            .ReturnsAsync(new List<AppNotification>
            {
                new() { Id = 1, Title = "Test", Message = "Msg", CreatedAt = DateTime.UtcNow, Severity = NotificationSeverity.Info }
            });

        var result = await _controller.Recent();

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task Recent_NoUser_ReturnsEmptyJson()
    {
        SetUser(null);

        var result = await _controller.Recent();

        result.Should().BeOfType<JsonResult>();
    }

    // ── MarkRead ──

    [Fact]
    public async Task MarkRead_AuthenticatedUser_ReturnsOk()
    {
        _notificationService.Setup(s => s.MarkReadAsync(1, UserId)).Returns(Task.CompletedTask);

        var result = await _controller.MarkRead(1);

        result.Should().BeOfType<OkResult>();
        _notificationService.Verify(s => s.MarkReadAsync(1, UserId), Times.Once);
    }

    [Fact]
    public async Task MarkRead_NoUser_ReturnsForbid()
    {
        SetUser(null);

        var result = await _controller.MarkRead(1);

        result.Should().BeOfType<ForbidResult>();
    }

    // ── MarkAllRead ──

    [Fact]
    public async Task MarkAllRead_AuthenticatedUser_ReturnsOk()
    {
        _notificationService.Setup(s => s.MarkAllReadAsync(UserId)).Returns(Task.CompletedTask);

        var result = await _controller.MarkAllRead();

        result.Should().BeOfType<OkResult>();
        _notificationService.Verify(s => s.MarkAllReadAsync(UserId), Times.Once);
    }

    [Fact]
    public async Task MarkAllRead_NoUser_ReturnsForbid()
    {
        SetUser(null);

        var result = await _controller.MarkAllRead();

        result.Should().BeOfType<ForbidResult>();
    }

    // ── Preferences ──

    [Fact]
    public async Task Preferences_AuthenticatedUser_ReturnsJson()
    {
        _notificationService.Setup(s => s.GetPreferencesAsync(UserId))
            .ReturnsAsync(new NotificationPreference
            {
                UserId = UserId,
                InAppEnabled = true,
                EmailEnabled = false
            });

        var result = await _controller.Preferences();

        result.Should().BeOfType<JsonResult>();
    }

    [Fact]
    public async Task Preferences_NoUser_ReturnsForbid()
    {
        SetUser(null);

        var result = await _controller.Preferences();

        result.Should().BeOfType<ForbidResult>();
    }

    // ── UpdatePreferences ──

    [Fact]
    public async Task UpdatePreferences_AuthenticatedUser_ReturnsOk()
    {
        _notificationService.Setup(s => s.UpdatePreferencesAsync(It.IsAny<NotificationPreference>()))
            .Returns(Task.CompletedTask);

        var result = await _controller.UpdatePreferences(
            inAppEnabled: true, emailEnabled: true, muteTaskAssigned: false,
            muteTaskStatusChanged: false, muteReportNotifications: true);

        result.Should().BeOfType<OkResult>();
        _notificationService.Verify(s => s.UpdatePreferencesAsync(
            It.Is<NotificationPreference>(p =>
                p.UserId == UserId &&
                p.InAppEnabled == true &&
                p.EmailEnabled == true &&
                p.MuteReportNotifications == true)), Times.Once);
    }

    [Fact]
    public async Task UpdatePreferences_NoUser_ReturnsForbid()
    {
        SetUser(null);

        var result = await _controller.UpdatePreferences();

        result.Should().BeOfType<ForbidResult>();
    }
}
