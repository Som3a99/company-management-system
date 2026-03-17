using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 1: Authentication &amp; Authorization tests.
    /// Maps to manual test plan scenarios 1.1–1.8.
    /// </summary>
    public class AuthenticationTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public AuthenticationTests(FullSystemTestFactory factory) => _factory = factory;

        // ── 1.1: Unauthenticated access to protected endpoints redirects to login ──

        [Theory]
        [InlineData("/Department")]
        [InlineData("/Employee")]
        [InlineData("/Project")]
        [InlineData("/Reporting")]
        [InlineData("/TaskBoard")]
        public async Task ProtectedEndpoints_RedirectUnauthenticated(string url)
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);

            var response = await client.GetAsync(url);

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
        }

        // ── 1.2: CEO has full access to all manager endpoints ──

        [Theory]
        [InlineData("/Department")]
        [InlineData("/Employee")]
        [InlineData("/Project")]
        [InlineData("/Reporting")]
        public async Task CeoCanAccessAllManagerEndpoints(string url)
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync(url);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 1.3 & 1.4: Employee cannot access management endpoints ──

        [Theory]
        [InlineData("/Department")]
        [InlineData("/Employee")]
        public async Task EmployeeCannotAccessManagementEndpoints(string url)
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId,
                allowRedirect: false);

            var response = await client.GetAsync(url);

            // Employee requests should be forbidden (403) for management pages
            response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.Redirect);
        }

        // ── 1.5: CEO can access audit report ──

        [Fact]
        public async Task CeoCanAccessAuditReport()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Reporting/Audit");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 1.6: DepartmentManager cannot access audit report ──

        [Fact]
        public async Task DeptManagerCannotAccessAuditReport()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting/Audit");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Extra: ProjectManager cannot access audit report ──

        [Fact]
        public async Task ProjectManagerCannotAccessAuditReport()
        {
            var client = FullSystemTestHelper.CreatePmClient(
                _factory, FullSystemTestHelper.ProjErpId);

            var response = await client.GetAsync("/Reporting/Audit");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Extra: Employee cannot delete department ──

        [Fact]
        public async Task EmployeeCannotDeleteDepartment()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync($"/Department/Delete/{FullSystemTestHelper.DeptEngId}");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Extra: DepartmentManager cannot delete department ──

        [Fact]
        public async Task DeptManagerCannotDeleteDepartment()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync($"/Department/Delete/{FullSystemTestHelper.DeptEngId}");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Extra: Unauthenticated cannot access Tasks API ──

        [Fact]
        public async Task TasksApi_RequiresAuthentication()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);

            var response = await client.GetAsync("/tasks");

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.OriginalString.Should().Contain("/Account/Login");
        }

        // ── Extra: Employee cannot access reporting ──

        [Fact]
        public async Task EmployeeCannotAccessReporting()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Reporting");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
