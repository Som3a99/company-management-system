using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 2: Department Management tests.
    /// Maps to manual test plan scenarios 2.1–2.14.
    /// </summary>
    public class DepartmentTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public DepartmentTests(FullSystemTestFactory factory) => _factory = factory;

        // ── 2.1: Index shows seeded departments ──

        [Fact]
        public async Task Index_ShowsSeededDepartments()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("HRD_101");
            content.Should().Contain("ENG_102");
            content.Should().Contain("FIN_103");
            content.Should().Contain("OPS_104");
        }

        // ── 2.2: Search filters results ──

        [Fact]
        public async Task Index_SearchFiltersResults()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department?search=Engineering");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("ENG_102");
        }

        // ── 2.3: Filter by manager status ──

        [Fact]
        public async Task Index_FilterByManagerStatus()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department?managerFilter=WithManager");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("HRD_101");
            content.Should().Contain("ENG_102");
        }

        // ── 2.4: Create form loads ──

        [Fact]
        public async Task Create_GetReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department/Create");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 2.6: Remote validation for duplicate code ──

        [Fact]
        public async Task RemoteValidation_DepartmentCode_ExistingReturnsFalse()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department/IsDepartmentCodeUnique?departmentCode=HRD_101");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("false");
        }

        // ── 2.6 (new code): Remote validation passes for new code ──

        [Fact]
        public async Task RemoteValidation_DepartmentCode_NewReturnsTrue()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department/IsDepartmentCodeUnique?departmentCode=MKT_201");
            var content = await response.Content.ReadAsStringAsync();

            content.Should().Contain("true");
        }

        // ── 2.8: Edit form loads ──

        [Fact]
        public async Task Edit_GetReturnsForm()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Department/Edit/{FullSystemTestHelper.DeptEngId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 2.10/2.11: Delete page loads (confirmation view) ──

        [Fact]
        public async Task Delete_GetShowsConfirmation_ForCeo()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Department/Delete/{FullSystemTestHelper.DeptOpsId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── 2.12: Department profile shows details ──

        [Fact]
        public async Task Profile_ShowsDepartmentDetails()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Department/Profile/{FullSystemTestHelper.DeptEngId}");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("Engineering");
        }

        // ── 2.13: Department employees list ──

        [Fact]
        public async Task DepartmentEmployees_ReturnsOk()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Department/DepartmentEmployees/{FullSystemTestHelper.DeptEngId}");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("Omar");
        }

        // ── 2.14: Department projects list ──

        [Fact]
        public async Task DepartmentProjects_ReturnsOk()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync($"/Department/DepartmentProjects/{FullSystemTestHelper.DeptEngId}");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            content.Should().Contain("PRJ-2026-001");
        }

        // ── Dept manager sees own department employees ──

        [Fact]
        public async Task DepartmentEmployees_Scoped_ForDeptManager()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync($"/Department/DepartmentEmployees/{FullSystemTestHelper.DeptEngId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Non-existent department returns 404 ──

        [Fact]
        public async Task NonExistentDepartment_RedirectsToIndex()
        {
            var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", FullSystemTestHelper.CeoUserId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "CEO");

            var response = await client.GetAsync("/Department/Profile/999");

            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }
    }
}
