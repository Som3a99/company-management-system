using ERP.BLL.Repositories;
using ERP.DAL.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 10: Soft Delete &amp; Data Integrity tests.
    /// Maps to manual test plan scenarios 10.1–10.5.
    /// Verifies global query filters, soft delete behavior, and code reuse logic.
    /// </summary>
    public class SoftDeleteDataIntegrityTests
    {
        // ── 10.1: Soft-deleted employee hidden from queries ──

        [Fact]
        public async Task SoftDeletedEmployee_IsHiddenFromQueries()
        {
            using var db = TestDbContextFactory.Create();
            db.Employees.Add(MakeEmployee(1, 1));
            db.Employees.Add(MakeEmployee(2, 1));
            db.SaveChanges();

            // Soft-delete employee 1
            var emp = db.Employees.Find(1)!;
            emp.IsDeleted = true;
            db.SaveChanges();

            // Normal query should not include soft-deleted
            var visible = await db.Employees.ToListAsync();
            visible.Should().ContainSingle();
            visible[0].Id.Should().Be(2);
        }

        [Fact]
        public async Task SoftDeletedEmployee_StillExistsWithIgnoreQueryFilters()
        {
            using var db = TestDbContextFactory.Create();
            db.Employees.Add(MakeEmployee(1, 1));
            db.SaveChanges();

            var emp = db.Employees.Find(1)!;
            emp.IsDeleted = true;
            db.SaveChanges();

            // IgnoreQueryFilters should still find it
            var all = await db.Employees.IgnoreQueryFilters().ToListAsync();
            all.Should().ContainSingle();
            all[0].IsDeleted.Should().BeTrue();
        }

        // ── 10.1: Repository soft-delete test ──

        [Fact]
        public async Task EmployeeRepository_DeleteAsync_SoftDeletes()
        {
            using var db = TestDbContextFactory.Create();
            db.Employees.Add(MakeEmployee(7, 1));
            db.SaveChanges();

            var repo = new EmployeeRepository(db, TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" }));
            await repo.DeleteAsync(7);
            db.SaveChanges();

            db.Employees.Count().Should().Be(0);
            db.Employees.IgnoreQueryFilters().Single(e => e.Id == 7).IsDeleted.Should().BeTrue();
        }

        // ── 10.1: Department soft-delete ──

        [Fact]
        public async Task DepartmentRepository_DeleteAsync_SoftDeletes()
        {
            using var db = TestDbContextFactory.Create();
            db.Departments.Add(new Department { Id = 1, DepartmentCode = "DEP_001", DepartmentName = "Test Dept" });
            db.SaveChanges();

            var repo = new DepartmentRepository(db,
                TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" }),
                new PassthroughCacheService());
            await repo.DeleteAsync(1);
            db.SaveChanges();

            db.Departments.Count().Should().Be(0);
            db.Departments.IgnoreQueryFilters().Single(d => d.Id == 1).IsDeleted.Should().BeTrue();
        }

        // ── 10.3: Soft-deleted project hidden from queries ──

        [Fact]
        public async Task SoftDeletedProject_IsHiddenFromQueries()
        {
            using var db = TestDbContextFactory.Create();
            db.Departments.Add(new Department { Id = 1, DepartmentCode = "D1", DepartmentName = "Dept" });
            db.Projects.Add(new Project { Id = 1, ProjectCode = "P1", ProjectName = "Proj", DepartmentId = 1, StartDate = DateTime.UtcNow });
            db.SaveChanges();

            var proj = db.Projects.Find(1)!;
            proj.IsDeleted = true;
            db.SaveChanges();

            var visible = await db.Projects.ToListAsync();
            visible.Should().BeEmpty();

            var all = await db.Projects.IgnoreQueryFilters().ToListAsync();
            all.Should().ContainSingle();
            all[0].IsDeleted.Should().BeTrue();
        }

        // ── 10.4: Reuse department code after soft delete ──

        [Fact]
        public async Task DepartmentCodeReuse_AllowedAfterSoftDelete()
        {
            using var db = TestDbContextFactory.Create();
            db.Departments.Add(new Department { Id = 1, DepartmentCode = "MKT_201", DepartmentName = "Marketing", IsDeleted = true });
            db.SaveChanges();

            var repo = new DepartmentRepository(db,
                TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" }),
                new PassthroughCacheService());

            // Code should be considered available since original is soft-deleted
            var exists = await repo.DepartmentCodeExistsAsync("MKT_201");
            exists.Should().BeFalse();
        }

        // ── 10.5: Reuse employee email after soft delete ──

        [Fact]
        public async Task EmployeeEmailReuse_AllowedAfterSoftDelete()
        {
            using var db = TestDbContextFactory.Create();
            var emp = MakeEmployee(1, 1);
            emp.Email = "reuse@company.com";
            emp.IsDeleted = true;
            db.Employees.Add(emp);
            db.SaveChanges();

            var repo = new EmployeeRepository(db, TestHttpContextFactory.CreateAccessor(roles: new[] { "CEO" }));

            // Email should be considered available since original is soft-deleted
            var exists = await repo.EmailExistsAsync("reuse@company.com");
            exists.Should().BeFalse();
        }

        // ── ProjectEmployee query filter hides soft-deleted relations ──

        [Fact]
        public async Task ProjectEmployeeFilter_HidesDeletedEmployees()
        {
            using var db = TestDbContextFactory.Create();
            db.Departments.Add(new Department { Id = 1, DepartmentCode = "D1", DepartmentName = "Dept" });
            db.Employees.Add(MakeEmployee(1, 1));
            db.Employees.Add(MakeEmployee(2, 1));
            db.Projects.Add(new Project { Id = 1, ProjectCode = "P1", ProjectName = "Proj", DepartmentId = 1, StartDate = DateTime.UtcNow });
            db.ProjectEmployees.Add(new ProjectEmployee { ProjectId = 1, EmployeeId = 1, AssignedAt = DateTime.UtcNow, AssignedBy = "test" });
            db.ProjectEmployees.Add(new ProjectEmployee { ProjectId = 1, EmployeeId = 2, AssignedAt = DateTime.UtcNow, AssignedBy = "test" });
            db.SaveChanges();

            // Soft-delete employee 1
            var emp = db.Employees.Find(1)!;
            emp.IsDeleted = true;
            db.SaveChanges();

            // ProjectEmployee query filter should hide the deleted employee's assignment
            var assignments = await db.ProjectEmployees.ToListAsync();
            assignments.Should().ContainSingle();
            assignments[0].EmployeeId.Should().Be(2);
        }

        // ── Notification archive filter ──

        [Fact]
        public async Task ArchivedNotifications_HiddenByDefault()
        {
            using var db = TestDbContextFactory.Create();
            SeedUser(db, "u-1");
            db.Notifications.Add(new AppNotification { RecipientUserId = "u-1", Title = "Active", Message = "msg", Type = NotificationType.TaskAssigned, IsArchived = false });
            db.Notifications.Add(new AppNotification { RecipientUserId = "u-1", Title = "Archived", Message = "msg", Type = NotificationType.TaskAssigned, IsArchived = true });
            db.SaveChanges();

            var visible = await db.Notifications.ToListAsync();
            visible.Should().ContainSingle();
            visible[0].Title.Should().Be("Active");
        }

        // ── Helper ──

        private static Employee MakeEmployee(int id, int departmentId) => new()
        {
            Id = id,
            FirstName = $"Emp{id}",
            LastName = "User",
            Email = $"emp{id}@test.local",
            PhoneNumber = "1234567",
            Position = "Dev",
            ImageUrl = "img",
            Gender = Gender.Male,
            DepartmentId = departmentId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        private static void SeedUser(ERP.DAL.Data.Contexts.ApplicationDbContext db, string userId)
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
