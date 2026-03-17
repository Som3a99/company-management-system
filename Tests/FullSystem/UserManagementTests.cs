using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 7: User Management tests.
    /// Maps to manual test plan scenarios 7.1–7.6.
    /// Tests UserManagement and Account controller authorization + page access.
    /// </summary>
    public class UserManagementTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public UserManagementTests(FullSystemTestFactory factory)
        {
            _factory = factory;
        }

        // ── 7.1: ITAdmin can access user management index ──

        [Fact]
        public async Task ITAdmin_CanAccessUserManagementIndex()
        {
            var client = FullSystemTestHelper.CreateItAdminClient(_factory);
            var response = await client.GetAsync("/UserManagement");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Redirect);
        }

        // ── 7.1: CEO can access user management index ──

        [Fact]
        public async Task CEO_CanAccessUserManagementIndex()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);
            var response = await client.GetAsync("/UserManagement");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Redirect);
        }

        // ── 7.1: Regular employee forbidden from user management ──

        [Fact]
        public async Task Employee_CannotAccessUserManagement()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync("/UserManagement");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── 7.2: EmployeesWithoutAccounts page accessible ──

        [Fact]
        public async Task ITAdmin_CanAccessEmployeesWithoutAccounts()
        {
            var client = FullSystemTestHelper.CreateItAdminClient(_factory);
            var response = await client.GetAsync("/UserManagement/EmployeesWithoutAccounts");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Redirect);
        }

        // ── 7.3: CreateAccount page accessible for valid employee ──

        [Fact]
        public async Task ITAdmin_CanAccessCreateAccountPage()
        {
            var client = FullSystemTestHelper.CreateItAdminClient(_factory);
            var response = await client.GetAsync($"/UserManagement/CreateAccount/{FullSystemTestHelper.EmpNadaId}");

            // May return OK (form) or NotFound (employee already has account)
            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.Redirect);
        }

        // ── 7.4: ChangeRole page accessible ──

        [Fact]
        public async Task CEO_CanAccessChangeRolePage()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);
            var response = await client.GetAsync($"/UserManagement/ChangeRole/{FullSystemTestHelper.ItAdminUserId}");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.Redirect);
        }

        // ── 7.4: Employee cannot change roles ──

        [Fact]
        public async Task Employee_CannotChangeRoles()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync($"/UserManagement/ChangeRole/{FullSystemTestHelper.ItAdminUserId}");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── 7.5: Unauthenticated redirect on user management ──

        [Fact]
        public async Task Unauthenticated_RedirectsFromUserManagement()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);
            var response = await client.GetAsync("/UserManagement");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.Redirect, HttpStatusCode.Unauthorized);
        }

        // ── Account controller tests ──

        // ── 7.6: Login page accessible without auth ──

        [Fact]
        public async Task LoginPage_IsAccessible()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);
            var response = await client.GetAsync("/Account/Login");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Profile page requires auth ──

        [Fact]
        public async Task Unauthenticated_CannotAccessProfile()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);
            var response = await client.GetAsync("/Account/Profile");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.Redirect, HttpStatusCode.Unauthorized);
        }

        // ── Authenticated user can access profile ──

        [Fact]
        public async Task AuthenticatedUser_CanAccessProfile()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync("/Account/Profile");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Redirect);
        }

        // ── ChangePassword page requires auth ──

        [Fact]
        public async Task Unauthenticated_CannotAccessChangePassword()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);
            var response = await client.GetAsync("/Account/ChangePassword");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.Redirect, HttpStatusCode.Unauthorized);
        }

        // ── Access denied page renders ──

        [Fact]
        public async Task AccessDeniedPage_Returns200()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync("/Account/AccessDenied");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── ForgotPassword page is public ──

        [Fact]
        public async Task ForgotPasswordPage_IsAccessible()
        {
            var client = FullSystemTestHelper.CreateUnauthenticatedClient(_factory);
            var response = await client.GetAsync("/Account/ForgotPassword");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── ResetPasswordByAdmin requires CEO/ITAdmin ──

        [Fact]
        public async Task Employee_CannotAccessResetPasswordByAdmin()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync("/Account/ResetPasswordByAdmin");

            response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.Redirect);
        }

        // ── DeptManager cannot access user management ──

        [Fact]
        public async Task DeptManager_CannotAccessUserManagement()
        {
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);
            var response = await client.GetAsync("/UserManagement");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
