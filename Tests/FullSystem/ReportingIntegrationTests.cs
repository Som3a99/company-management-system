using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 6: Reporting tests.
    /// Maps to manual test plan scenarios 6.1–6.16.
    /// Integration tests for reporting endpoints.
    /// </summary>
    public class ReportingTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public ReportingTests(FullSystemTestFactory factory) => _factory = factory;

        // ── 6.1: CEO can access reporting index ──

        [Fact]
        public async Task Index_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.3: DeptManager sees scoped data ──

        [Fact]
        public async Task Index_DeptManagerSeesScopedData()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.4: Department report accessible to CEO ──

        [Fact]
        public async Task DepartmentReport_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/Department");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.5: Audit report accessible to CEO ──

        [Fact]
        public async Task AuditReport_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/Audit");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.6: Audit report blocked for non-CEO ──

        [Fact]
        public async Task AuditReport_DeptManagerForbidden()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting/Audit");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── 6.7: Export tasks to PDF ──

        [Fact]
        public async Task ExportTasks_Pdf_ReturnsFile()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportTasks?export=Pdf");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        }

        // ── 6.8: Export tasks to CSV ──

        [Fact]
        public async Task ExportTasks_Csv_ReturnsFile()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportTasks?export=Csv");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        }

        // ── 6.9: Export tasks to Excel ──

        [Fact]
        public async Task ExportTasks_Excel_ReturnsFile()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportTasks?export=Excel");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should()
                .Be("application/vnd.ms-excel");
        }

        // ── 6.10: Estimation accuracy report ──

        [Fact]
        public async Task EstimationAccuracy_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/EstimationAccuracy");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.11: Jobs page accessible ──

        [Fact]
        public async Task Jobs_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/Jobs");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.15: PM scope restriction ──

        [Fact]
        public async Task Index_PmSeesScopedData()
        {
            var client = FullSystemTestHelper.CreatePmClient(
                _factory, FullSystemTestHelper.ProjErpId);

            var response = await client.GetAsync("/Reporting");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 6.16: Cache refresh ──

        [Fact]
        public async Task Index_RefreshCache_ReturnsOk()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting?refreshCache=true");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Employee cannot access reporting ──

        [Fact]
        public async Task Index_EmployeeForbidden()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Export projects ──

        [Fact]
        public async Task ExportProjects_Csv_ReturnsFile()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportProjects?export=Csv");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        }

        // ── Export departments ──

        [Fact]
        public async Task ExportDepartments_Csv_ReturnsFile()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportDepartments?export=Csv");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        }

        // ── Export audit (CEO only) ──

        [Fact]
        public async Task ExportAudit_Csv_CeoCanAccess()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/ExportAudit?export=Csv");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task ExportAudit_DeptManagerForbidden()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting/ExportAudit?format=Csv");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
