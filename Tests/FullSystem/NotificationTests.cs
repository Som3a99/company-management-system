using ERP.BLL.Services;
using ERP.DAL.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 8: Notification tests.
    /// Maps to manual test plan scenarios 8.1–8.9.
    /// Covers notification creation, retrieval, marking, and preferences.
    /// </summary>
    public class NotificationTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public NotificationTests(FullSystemTestFactory factory) => _factory = factory;

        // ── 8.3 & 8.4: Notification endpoint accessible ──

        [Fact]
        public async Task Notifications_Index_AuthenticatedUserCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Notifications");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 8.3: Unread count returns JSON ──

        [Fact]
        public async Task UnreadCount_ReturnsJson()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Notifications/UnreadCount");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("count");
        }

        // ── 8.4: Recent notifications endpoint ──

        [Fact]
        public async Task Recent_ReturnsJsonArray()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Notifications/Recent");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 8.7: Full notification page with filters ──

        [Fact]
        public async Task Index_WithSeverityFilter_ReturnsOk()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Notifications?severity=Warning");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 8.8: Preferences endpoint accessible ──

        [Fact]
        public async Task Preferences_ReturnsJson()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Notifications/Preferences");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("inAppEnabled");
        }

        // ── Unauthenticated access blocked ──

        [Fact]
        public async Task Notifications_Unauthenticated_RedirectsToLogin()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);

            var response = await client.GetAsync("/Notifications");

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
        }
    }

    /// <summary>
    /// NotificationService unit tests.
    /// Tests notification creation logic, muting, and preference respecting.
    /// </summary>
    public class NotificationServiceUnitTests
    {
        [Fact]
        public async Task CreateAsync_SavesNotification()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.CreateAsync("u-1", "Test Title", "Test Message", NotificationType.TaskAssigned);

            db.Notifications.Should().ContainSingle();
            var n = db.Notifications.First();
            n.Title.Should().Be("Test Title");
            n.Message.Should().Be("Test Message");
            n.RecipientUserId.Should().Be("u-1");
        }

        [Fact]
        public async Task CreateAsync_EmptyUserId_DoesNothing()
        {
            using var db = TestDbContextFactory.Create();
            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.CreateAsync("", "Title", "Message", NotificationType.TaskAssigned);

            db.Notifications.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateForManyAsync_CreatesForAllRecipients()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            SeedUser(db, "u-2");
            SeedUser(db, "u-3");
            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.CreateForManyAsync(
                new[] { "u-1", "u-2", "u-3" },
                "Broadcast", "Message", NotificationType.TaskAssigned);

            db.Notifications.Should().HaveCount(3);
        }

        [Fact]
        public async Task CreateAsync_MutedType_DoesNotCreate()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = "u-1",
                MuteTaskAssigned = true,
                InAppEnabled = true
            });
            db.SaveChanges();

            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.CreateAsync("u-1", "Task Assigned", "msg", NotificationType.TaskAssigned);

            db.Notifications.Should().BeEmpty();
        }

        [Fact]
        public async Task CreateAsync_CriticalSeverity_BypassesMuting()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = "u-1",
                MuteTaskAssigned = true,
                InAppEnabled = true
            });
            db.SaveChanges();

            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.CreateAsync("u-1", "Critical", "msg",
                NotificationType.TaskAssigned,
                severity: NotificationSeverity.Critical);

            db.Notifications.Should().ContainSingle();
        }

        [Fact]
        public async Task MarkRead_SetsIsReadAndTimestamp()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.Notifications.Add(new AppNotification
            {
                RecipientUserId = "u-1",
                Title = "Test",
                Message = "msg",
                Type = NotificationType.TaskAssigned,
                IsRead = false
            });
            db.SaveChanges();

            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());
            var notificationId = db.Notifications.First().Id;

            await service.MarkReadAsync(notificationId, "u-1");

            var n = db.Notifications.First();
            n.IsRead.Should().BeTrue();
            n.ReadAt.Should().NotBeNull();
        }

        [Fact]
        public async Task MarkAllRead_MarksAllForUser()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.Notifications.AddRange(
                new AppNotification { RecipientUserId = "u-1", Title = "N1", Message = "m", Type = NotificationType.TaskAssigned, IsRead = false },
                new AppNotification { RecipientUserId = "u-1", Title = "N2", Message = "m", Type = NotificationType.TaskStatusChanged, IsRead = false });
            db.SaveChanges();

            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            await service.MarkAllReadAsync("u-1");

            db.Notifications.Should().OnlyContain(n => n.IsRead);
        }

        [Fact]
        public async Task GetUnreadCount_ReturnsCorrectCount()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.Notifications.AddRange(
                new AppNotification { RecipientUserId = "u-1", Title = "N1", Message = "m", Type = NotificationType.TaskAssigned, IsRead = false },
                new AppNotification { RecipientUserId = "u-1", Title = "N2", Message = "m", Type = NotificationType.TaskStatusChanged, IsRead = true },
                new AppNotification { RecipientUserId = "u-1", Title = "N3", Message = "m", Type = NotificationType.ReportReady, IsRead = false });
            db.SaveChanges();

            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            var count = await service.GetUnreadCountAsync("u-1");

            count.Should().Be(2);
        }

        [Fact]
        public async Task GetPreferencesAsync_ReturnsDefaults_WhenNoneExist()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            var service = new NotificationService(db, Mock.Of<ILogger<NotificationService>>());

            var prefs = await service.GetPreferencesAsync("u-1");

            prefs.InAppEnabled.Should().BeTrue();
            prefs.MuteTaskAssigned.Should().BeFalse();
        }

        private static void SeedUser(ERP.DAL.Data.Contexts.ApplicationDbContext db, string userId)
        {
            if (!db.Users.Any(u => u.Id == userId))
            {
                db.Users.Add(new ERP.DAL.Models.ApplicationUser
                {
                    Id = userId,
                    UserName = $"user-{userId}",
                    NormalizedUserName = $"USER-{userId}".ToUpperInvariant(),
                    Email = $"{userId}@test.local",
                    NormalizedEmail = $"{userId}@TEST.LOCAL",
                    SecurityStamp = Guid.NewGuid().ToString()
                });
                db.SaveChanges();
            }
        }
    }
}
