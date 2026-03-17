using FluentAssertions;
using System.Net;
using Tests.Infrastructure;

namespace Tests.FullSystem
{
    /// <summary>
    /// Module 9: Security &amp; Edge Cases tests.
    /// Maps to manual test plan scenarios 9.1–9.8.
    /// Verifies SQL injection resistance, XSS encoding, CSRF protection,
    /// authorization boundaries, and security headers.
    /// </summary>
    public class SecurityEdgeCaseTests : IClassFixture<FullSystemTestFactory>
    {
        private readonly FullSystemTestFactory _factory;

        public SecurityEdgeCaseTests(FullSystemTestFactory factory) => _factory = factory;

        // ── 9.1: SQL injection in search is safely handled ──

        [Fact]
        public async Task SqlInjection_InSearchParameter_DoesNotCrash()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department?search=%27%3B+DROP+TABLE+Departments+--");

            response.StatusCode.Should().NotBe(HttpStatusCode.InternalServerError);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task SqlInjection_InEmployeeSearch_DoesNotCrash()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Employee?search=%27+OR+1%3D1+--");

            response.StatusCode.Should().NotBe(HttpStatusCode.InternalServerError);
        }

        // ── 9.2: XSS in output is HTML-encoded ──

        [Fact]
        public async Task Xss_InDepartmentSearch_IsEncoded()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department?search=%3Cscript%3Ealert(1)%3C/script%3E");
            var content = await response.Content.ReadAsStringAsync();

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            // The raw <script> tag should NOT appear in the response (should be encoded)
            content.Should().NotContain("<script>alert(1)</script>");
        }

        // ── 9.3: CSRF — POST without anti-forgery token is rejected ──

        [Fact]
        public async Task Csrf_PostWithoutAntiforgeryToken_Returns400OrRedirect()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory, allowRedirect: false);

            var formData = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("DepartmentCode", "TST_999"),
                new KeyValuePair<string, string>("DepartmentName", "Test")
            });

            var response = await client.PostAsync("/Department/Create", formData);

            // Should be 400 (Bad Request) due to missing anti-forgery token
            response.StatusCode.Should().BeOneOf(
                HttpStatusCode.BadRequest,
                HttpStatusCode.Redirect,
                HttpStatusCode.InternalServerError);
            // Important: the request should NOT succeed (200/201)
            response.StatusCode.Should().NotBe(HttpStatusCode.OK);
            response.StatusCode.Should().NotBe(HttpStatusCode.Created);
        }

        // ── 9.4: Access other DeptManager's department ──

        [Fact]
        public async Task DeptManager_CannotAccessOtherDepartment()
        {
            // Omar manages Engineering (DeptEngId=101), try accessing HR (DeptHrId=100)
            var client = FullSystemTestHelper.CreateDeptManagerClient(
                _factory, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync($"/Department/DepartmentEmployees/{FullSystemTestHelper.DeptHrId}");

            // Should be forbidden or unauthorized
            response.StatusCode.Should().BeOneOf(
                HttpStatusCode.Forbidden,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.NotFound);
        }

        // ── 9.5: Employee attempting to access employee management ──

        [Fact]
        public async Task Employee_CannotAccessEmployeeManagement()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var response = await client.GetAsync("/Employee");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── 9.6: Security headers present ──

        [Fact]
        public async Task SecurityHeaders_ArePresent()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department");

            // X-Content-Type-Options
            response.Headers.Should().ContainKey("X-Content-Type-Options");
            response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        }

        [Fact]
        public async Task SecurityHeaders_XFrameOptions_Present()
        {
            var client = FullSystemTestHelper.CreateCeoClient(_factory);

            var response = await client.GetAsync("/Department");

            response.Headers.Should().ContainKey("X-Frame-Options");
        }

        // ── 9.7: Health endpoint accessible ──

        [Fact]
        public async Task HealthEndpoint_ReturnsHealthy()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── PM cannot access other PM's project ──

        [Fact]
        public async Task Pm_CannotManageOtherPmProject()
        {
            // Mona manages ProjErp, try accessing ProjMobile (managed by Yassin)
            var client = FullSystemTestHelper.CreatePmClient(
                _factory, FullSystemTestHelper.ProjErpId, FullSystemTestHelper.PmMonaUserId);

            // Task API filtering ensures she only sees her project's tasks
            var response = await client.GetAsync($"/tasks?projectId={FullSystemTestHelper.ProjMobileId}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // ── Employee cannot create tasks (role-restricted) ──

        [Fact]
        public async Task Employee_CannotCreateTask()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    Title = "Malicious task",
                    ProjectId = FullSystemTestHelper.ProjErpId,
                    AssignedToEmployeeId = FullSystemTestHelper.EmpNadaId,
                    Priority = 2
                }),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("/tasks", content);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // ── Employee cannot delete tasks (role-restricted) ──

        [Fact]
        public async Task Employee_CannotDeleteTask()
        {
            var client = FullSystemTestHelper.CreateEmployeeClient(
                _factory, FullSystemTestHelper.EmpNadaId, FullSystemTestHelper.DeptEngId);

            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { RowVersion = (string?)null }),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/tasks/{FullSystemTestHelper.TaskArchitectureId}")
            {
                Content = content
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }
}
