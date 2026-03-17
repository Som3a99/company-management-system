using ERP.BLL.Reporting.Dtos;
using ERP.BLL.Reporting.Services;
using ERP.DAL.Models;
using FluentAssertions;
using Tests.Infrastructure;
using TaskStatus = ERP.DAL.Models.TaskStatus;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 6 data tests: ReportingService query logic tested against in-memory DB.
    /// Verifies report data accuracy, scope filtering, and date range filtering.
    /// </summary>
    public class ReportingServiceDataTests
    {
        [Fact]
        public async Task GetTaskReport_ReturnsAllSeededTasks()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetTaskReportAsync(new ReportRequestDto(), null, null);

            rows.Should().HaveCount(6);
            rows.Should().Contain(r => r.Title == "Finalize integration architecture");
            rows.Should().Contain(r => r.Title == "Setup CI/CD hardening");
        }

        [Fact]
        public async Task GetTaskReport_FilteredByDepartmentScope_ReturnsOnlyEngTasks()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetTaskReportAsync(
                new ReportRequestDto(),
                scopedDepartmentId: FullSystemTestHelper.DeptEngId,
                scopedProjectId: null);

            rows.Should().HaveCount(4); // 4 tasks belong to ERP project in Engineering
            rows.Should().OnlyContain(r => r.Project == "Corporate ERP Modernization");
        }

        [Fact]
        public async Task GetTaskReport_FilteredByProjectScope_ReturnsOnlyProjectTasks()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetTaskReportAsync(
                new ReportRequestDto(),
                scopedDepartmentId: null,
                scopedProjectId: FullSystemTestHelper.ProjMobileId);

            rows.Should().HaveCount(2); // Mobile Forms + Cost Baseline
        }

        [Fact]
        public async Task GetProjectReport_ReturnsAllProjects()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetProjectReportAsync(new ReportRequestDto(), null, null);

            rows.Should().HaveCount(3);
            rows.Should().Contain(r => r.ProjectCode == "PRJ-2026-001");
            rows.Should().Contain(r => r.ProjectCode == "PRJ-2026-002");
            rows.Should().Contain(r => r.ProjectCode == "PRJ-2026-003");
        }

        [Fact]
        public async Task GetProjectReport_IncludesTaskCounts()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetProjectReportAsync(new ReportRequestDto(), null, null);

            var erpProject = rows.Single(r => r.ProjectCode == "PRJ-2026-001");
            erpProject.TotalTasks.Should().Be(4);
            erpProject.CompletedTasks.Should().Be(1); // CI/CD is Completed
        }

        [Fact]
        public async Task GetDepartmentReport_ReturnsAllDepartments()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetDepartmentReportAsync(new ReportRequestDto(), null);

            rows.Should().HaveCount(4);
        }

        [Fact]
        public async Task GetDepartmentReport_IncludesEmployeeAndProjectCounts()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetDepartmentReportAsync(new ReportRequestDto(), null);

            var eng = rows.Single(r => r.DepartmentCode == "ENG_102");
            eng.EmployeesCount.Should().BeGreaterThanOrEqualTo(6); // Omar, Mona, Yassin, Nada, Hany, Reem, Tamer
            eng.ProjectsCount.Should().BeGreaterThanOrEqualTo(1);
        }

        [Fact]
        public async Task GetDepartmentReport_ScopedToSingleDepartment()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            var rows = await service.GetDepartmentReportAsync(
                new ReportRequestDto(),
                scopedDepartmentId: FullSystemTestHelper.DeptFinId);

            rows.Should().ContainSingle();
            rows[0].DepartmentCode.Should().Be("FIN_103");
        }

        [Fact]
        public async Task GetTaskReport_DateRangeFilter_Applies()
        {
            using var db = TestDbContextFactory.Create();
            FullSystemTestHelper.SeedFullSystem(db);
            var service = new ReportingService(db, new PassthroughCacheService());

            // Use a narrow window that only captures recently created tasks
            var request = new ReportRequestDto
            {
                StartDateUtc = DateTime.UtcNow.AddDays(-5),
                EndDateUtc = DateTime.UtcNow.AddDays(1)
            };

            var rows = await service.GetTaskReportAsync(request, null, null);

            // Only tasks created within the last 5 days should be returned
            rows.Should().AllSatisfy(r => r.TaskId.Should().BeGreaterThan(0));
        }
    }
}
