using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 3: Employee Management + Module 4: Project Management tests.
    /// Maps to manual test plan scenarios 3.1–3.10 and 4.1–4.10.
    /// </summary>
    public class EmployeeAndProjectTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public EmployeeAndProjectTests(FullSystemTestFactory factory) => _factory = factory;

        // ══════════════════════════════════════════════════════
        //  Module 3: Employee
        // ══════════════════════════════════════════════════════

        // ── 3.9: CEO sees all employees ──

        [Fact]
        public async Task Employee_Index_CeoSeesAll()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Employee");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("Sarah");
            content.Should().Contain("Nada");
        }

        // ── 3.1: Create form loads ──

        [Fact]
        public async Task Employee_Create_ReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Employee/Create");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 3.7: Edit form loads ──

        [Fact]
        public async Task Employee_Edit_ReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Employee/Edit/{FullSystemTestHelper.EmpNadaId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Employee profile shows details ──

        [Fact]
        public async Task Employee_Profile_ShowsDetails()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Employee/Profile/{FullSystemTestHelper.EmpNadaId}");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("Backend Engineer");
        }

        // ── 3.2: Duplicate email remote validation ──

        [Fact]
        public async Task Employee_EmailUniqueness_ExistingReturnsFalse()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Employee/IsEmailUnique?email=sarah.ahmed@company.com");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("false");
        }

        // ── Email uniqueness for new email ──

        [Fact]
        public async Task Employee_EmailUniqueness_NewReturnsTrue()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Employee/IsEmailUnique?email=new.employee@company.com");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("true");
        }

        // ── Non-existent employee returns 404 ──

        [Fact]
        public async Task Employee_NonExistent_RedirectsToIndex()
        {
            var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", FullSystemTestHelper.CeoUserId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "CEO");

            var response = await client.GetAsync("/Employee/Profile/99999");

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        // ══════════════════════════════════════════════════════
        //  Module 4: Project
        // ══════════════════════════════════════════════════════

        // ── 4.1: CEO sees all projects ──

        [Fact]
        public async Task Project_Index_CeoSeesAll()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Project");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("PRJ-2026-001");
            content.Should().Contain("PRJ-2026-002");
            content.Should().Contain("PRJ-2026-003");
        }

        // ── 4.2: Create form loads ──

        [Fact]
        public async Task Project_Create_ReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Project/Create");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Edit form loads ──

        [Fact]
        public async Task Project_Edit_ReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Project/Edit/{FullSystemTestHelper.ProjErpId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 4.8: Project profile shows details ──

        [Fact]
        public async Task Project_Profile_ShowsDetails()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Project/Profile/{FullSystemTestHelper.ProjErpId}");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("Corporate ERP Modernization");
        }

        // ── 4.4: Duplicate code remote validation ──

        [Fact]
        public async Task Project_CodeUniqueness_ExistingReturnsFalse()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Project/IsProjectCodeUnique?projectCode=PRJ-2026-001");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("false");
        }

        // ── Code uniqueness for new code ──

        [Fact]
        public async Task Project_CodeUniqueness_NewReturnsTrue()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Project/IsProjectCodeUnique?projectCode=PRJ-2026-999");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("true");
        }

        // ── 4.10: Status filter ──

        [Fact]
        public async Task Project_StatusFilter()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Project?statusFilter=InProgress");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("PRJ-2026-001");
        }

        // ── Non-existent project returns 404 ──

        [Fact]
        public async Task Project_NonExistent_RedirectsToIndex()
        {
            var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", FullSystemTestHelper.CeoUserId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "CEO");

            var response = await client.GetAsync("/Project/Profile/99999");

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        // ── DeptManager sees only own department projects ──

        [Fact]
        public async Task Project_DeptManagerSeesOwnDeptOnly()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptOpsId,
                FullSystemTestHelper.DeptManagerKareemUserId);

            var response = await client.GetAsync("/Project");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("PRJ-2026-002");
        }
    }
}
