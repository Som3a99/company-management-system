using ERP.DAL.Data.Contexts;
using ERP.DAL.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http;
using System.Security.Claims;
using TaskStatus = ERP.DAL.Models.TaskStatus;

namespace Tests.Infrastructure
{
    /// <summary>
    /// Shared helpers and seed data for full-system automated tests.
    /// Mirrors the manual QA seed from SystemDataSeeder.
    /// </summary>
    internal static class FullSystemTestHelper
    {
        // ── User IDs ──────────────────────────────────────────
        public const string CeoUserId = "uid-ceo";
        public const string ItAdminUserId = "uid-itadmin";
        public const string DeptManagerSarahUserId = "uid-sarah";
        public const string DeptManagerOmarUserId = "uid-omar";
        public const string DeptManagerLailaUserId = "uid-laila";
        public const string DeptManagerKareemUserId = "uid-kareem";
        public const string PmMonaUserId = "uid-mona";
        public const string PmYassinUserId = "uid-yassin";
        public const string EmployeeNadaUserId = "uid-nada";
        public const string EmployeeHanyUserId = "uid-hany";
        public const string EmployeeReemUserId = "uid-reem";
        public const string EmployeeTamerUserId = "uid-tamer";
        public const string EmployeeDinaUserId = "uid-dina";
        public const string EmployeeFadyUserId = "uid-fady";

        // ── Department IDs ────────────────────────────────────
        public const int DeptHrId = 100;
        public const int DeptEngId = 101;
        public const int DeptFinId = 102;
        public const int DeptOpsId = 103;

        // ── Employee IDs ──────────────────────────────────────
        public const int EmpSarahId = 1000;
        public const int EmpOmarId = 1001;
        public const int EmpLailaId = 1002;
        public const int EmpKareemId = 1003;
        public const int EmpMonaId = 1004;
        public const int EmpYassinId = 1005;
        public const int EmpNadaId = 1006;
        public const int EmpHanyId = 1007;
        public const int EmpReemId = 1008;
        public const int EmpTamerId = 1009;
        public const int EmpDinaId = 1010;
        public const int EmpFadyId = 1011;

        // ── Project IDs ───────────────────────────────────────
        public const int ProjErpId = 1000;
        public const int ProjMobileId = 1001;
        public const int ProjAnalyticsId = 1002;

        // ── Task IDs ──────────────────────────────────────────
        public const int TaskArchitectureId = 1000;
        public const int TaskUiRefreshId = 1001;
        public const int TaskRegressionId = 1002;
        public const int TaskCiCdId = 1003;
        public const int TaskMobileFormsId = 1004;
        public const int TaskCostBaselineId = 1005;

        // ── HTTP Client Factories ─────────────────────────────

        public static HttpClient CreateCeoClient(WebApplicationFactory<ERP.PL.Program> factory, bool allowRedirect = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", CeoUserId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "CEO");
            return client;
        }

        public static HttpClient CreateItAdminClient(WebApplicationFactory<ERP.PL.Program> factory, bool allowRedirect = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", ItAdminUserId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "ITAdmin");
            return client;
        }

        public static HttpClient CreateDeptManagerClient(
            WebApplicationFactory<ERP.PL.Program> factory,
            int departmentId,
            string userId = DeptManagerOmarUserId,
            bool allowRedirect = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", userId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "Employee,DepartmentManager");
            client.DefaultRequestHeaders.Add("X-Test-Claims",
                $"ManagedDepartmentId={departmentId};DepartmentId={departmentId};EmployeeId={GetEmployeeIdForUser(userId)}");
            return client;
        }

        public static HttpClient CreatePmClient(
            WebApplicationFactory<ERP.PL.Program> factory,
            int projectId,
            string userId = PmMonaUserId,
            bool allowRedirect = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", userId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "Employee,ProjectManager");
            client.DefaultRequestHeaders.Add("X-Test-Claims",
                $"ManagedProjectId={projectId};EmployeeId={GetEmployeeIdForUser(userId)};DepartmentId={DeptEngId}");
            return client;
        }

        public static HttpClient CreateEmployeeClient(
            WebApplicationFactory<ERP.PL.Program> factory,
            int employeeId,
            int departmentId,
            string userId = EmployeeNadaUserId,
            bool allowRedirect = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = allowRedirect
            });
            client.DefaultRequestHeaders.Add("X-Test-Auth", userId);
            client.DefaultRequestHeaders.Add("X-Test-Roles", "Employee");
            client.DefaultRequestHeaders.Add("X-Test-Claims",
                $"EmployeeId={employeeId};DepartmentId={departmentId}");
            return client;
        }

        public static HttpClient CreateUnauthenticatedClient(WebApplicationFactory<ERP.PL.Program> factory)
        {
            return factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
        }

        // ── Seed ──────────────────────────────────────────────

        public static void SeedFullSystem(ApplicationDbContext db)
        {
            var now = DateTime.UtcNow;

            // ── Departments ───────────────────────────────────
            var deptHr = new Department { Id = DeptHrId, DepartmentCode = "HRD_101", DepartmentName = "Human Resources", CreatedAt = now };
            var deptEng = new Department { Id = DeptEngId, DepartmentCode = "ENG_102", DepartmentName = "Engineering", CreatedAt = now };
            var deptFin = new Department { Id = DeptFinId, DepartmentCode = "FIN_103", DepartmentName = "Finance", CreatedAt = now };
            var deptOps = new Department { Id = DeptOpsId, DepartmentCode = "OPS_104", DepartmentName = "Operations", CreatedAt = now };
            db.Departments.AddRange(deptHr, deptEng, deptFin, deptOps);

            // ── Employees ─────────────────────────────────────
            var sarah = MakeEmployee(EmpSarahId, "Sarah", "Ahmed", "sarah.ahmed@company.com", "HR Manager", Gender.Female, DeptHrId, DeptManagerSarahUserId);
            var omar = MakeEmployee(EmpOmarId, "Omar", "Hassan", "omar.hassan@company.com", "Engineering Manager", Gender.Male, DeptEngId, DeptManagerOmarUserId);
            var laila = MakeEmployee(EmpLailaId, "Laila", "Nasser", "laila.nasser@company.com", "Finance Manager", Gender.Female, DeptFinId, DeptManagerLailaUserId);
            var kareem = MakeEmployee(EmpKareemId, "Kareem", "Youssef", "kareem.youssef@company.com", "Operations Manager", Gender.Male, DeptOpsId, DeptManagerKareemUserId);
            var mona = MakeEmployee(EmpMonaId, "Mona", "Farouk", "mona.farouk@company.com", "Project Manager", Gender.Female, DeptEngId, PmMonaUserId);
            var yassin = MakeEmployee(EmpYassinId, "Yassin", "Ali", "yassin.ali@company.com", "Project Manager", Gender.Male, DeptEngId, PmYassinUserId);
            var nada = MakeEmployee(EmpNadaId, "Nada", "Mostafa", "nada.mostafa@company.com", "Backend Engineer", Gender.Female, DeptEngId, EmployeeNadaUserId);
            var hany = MakeEmployee(EmpHanyId, "Hany", "Saad", "hany.saad@company.com", "Frontend Engineer", Gender.Male, DeptEngId, EmployeeHanyUserId);
            var reem = MakeEmployee(EmpReemId, "Reem", "Gamal", "reem.gamal@company.com", "QA Engineer", Gender.Female, DeptEngId, EmployeeReemUserId);
            var tamer = MakeEmployee(EmpTamerId, "Tamer", "Fathy", "tamer.fathy@company.com", "DevOps Engineer", Gender.Male, DeptEngId, EmployeeTamerUserId);
            var dina = MakeEmployee(EmpDinaId, "Dina", "Adel", "dina.adel@company.com", "HR Specialist", Gender.Female, DeptHrId, EmployeeDinaUserId);
            var fady = MakeEmployee(EmpFadyId, "Fady", "Ibrahim", "fady.ibrahim@company.com", "Accountant", Gender.Male, DeptFinId, EmployeeFadyUserId);
            db.Employees.AddRange(sarah, omar, laila, kareem, mona, yassin, nada, hany, reem, tamer, dina, fady);
            db.SaveChanges();

            // ── Department Managers ───────────────────────────
            deptHr.ManagerId = EmpSarahId;
            deptEng.ManagerId = EmpOmarId;
            deptFin.ManagerId = EmpLailaId;
            deptOps.ManagerId = EmpKareemId;
            db.SaveChanges();

            // ── Projects ──────────────────────────────────────
            var projErp = new Project
            {
                Id = ProjErpId,
                ProjectCode = "PRJ-2026-001",
                ProjectName = "Corporate ERP Modernization",
                DepartmentId = DeptEngId,
                ProjectManagerId = EmpMonaId,
                Status = ProjectStatus.InProgress,
                StartDate = now.AddMonths(-3),
                EndDate = now.AddMonths(9),
                Budget = 1_500_000m,
                CreatedAt = now
            };
            var projMobile = new Project
            {
                Id = ProjMobileId,
                ProjectCode = "PRJ-2026-002",
                ProjectName = "Field Operations Mobility",
                DepartmentId = DeptOpsId,
                ProjectManagerId = EmpYassinId,
                Status = ProjectStatus.Planning,
                StartDate = now.AddMonths(-1),
                EndDate = now.AddMonths(6),
                Budget = 920_000m,
                CreatedAt = now
            };
            var projAnalytics = new Project
            {
                Id = ProjAnalyticsId,
                ProjectCode = "PRJ-2026-003",
                ProjectName = "Talent Analytics Platform",
                DepartmentId = DeptHrId,
                Status = ProjectStatus.OnHold,
                StartDate = now.AddMonths(-2),
                Budget = 640_000m,
                CreatedAt = now
            };
            db.Projects.AddRange(projErp, projMobile, projAnalytics);
            db.SaveChanges();

            // ── Project Employee Assignments ──────────────────
            db.ProjectEmployees.AddRange(
                new ProjectEmployee { ProjectId = ProjErpId, EmployeeId = EmpNadaId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjErpId, EmployeeId = EmpHanyId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjErpId, EmployeeId = EmpReemId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjErpId, EmployeeId = EmpTamerId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjErpId, EmployeeId = EmpMonaId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjMobileId, EmployeeId = EmpKareemId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjMobileId, EmployeeId = EmpFadyId, AssignedAt = now, AssignedBy = CeoUserId },
                new ProjectEmployee { ProjectId = ProjMobileId, EmployeeId = EmpYassinId, AssignedAt = now, AssignedBy = CeoUserId });
            db.SaveChanges();

            // ── Tasks ─────────────────────────────────────────
            db.TaskItems.AddRange(
                new TaskItem
                {
                    Id = TaskArchitectureId,
                    Title = "Finalize integration architecture",
                    ProjectId = ProjErpId,
                    AssignedToEmployeeId = EmpNadaId,
                    CreatedByUserId = PmMonaUserId,
                    Status = TaskStatus.InProgress,
                    Priority = TaskPriority.Critical,
                    StartDate = now.AddDays(-14),
                    DueDate = now.AddDays(7),
                    EstimatedHours = 40m,
                    ActualHours = 20m,
                    CreatedAt = now.AddDays(-14),
                    UpdatedAt = now.AddDays(-1)
                },
                new TaskItem
                {
                    Id = TaskUiRefreshId,
                    Title = "Implement employee profile UI refresh",
                    ProjectId = ProjErpId,
                    AssignedToEmployeeId = EmpHanyId,
                    CreatedByUserId = PmMonaUserId,
                    Status = TaskStatus.New,
                    Priority = TaskPriority.High,
                    DueDate = now.AddDays(21),
                    EstimatedHours = 24m,
                    ActualHours = 0m,
                    CreatedAt = now.AddDays(-7),
                    UpdatedAt = now.AddDays(-7)
                },
                new TaskItem
                {
                    Id = TaskRegressionId,
                    Title = "Create regression test pack",
                    ProjectId = ProjErpId,
                    AssignedToEmployeeId = EmpReemId,
                    CreatedByUserId = PmMonaUserId,
                    Status = TaskStatus.Blocked,
                    Priority = TaskPriority.Medium,
                    DueDate = now.AddDays(14),
                    EstimatedHours = 16m,
                    ActualHours = 4m,
                    CreatedAt = now.AddDays(-10),
                    UpdatedAt = now.AddDays(-3)
                },
                new TaskItem
                {
                    Id = TaskCiCdId,
                    Title = "Setup CI/CD hardening",
                    ProjectId = ProjErpId,
                    AssignedToEmployeeId = EmpTamerId,
                    CreatedByUserId = PmMonaUserId,
                    Status = TaskStatus.Completed,
                    Priority = TaskPriority.High,
                    StartDate = now.AddDays(-21),
                    DueDate = now.AddDays(-7),
                    CompletedAt = now.AddDays(-8),
                    EstimatedHours = 20m,
                    ActualHours = 18m,
                    CreatedAt = now.AddDays(-21),
                    UpdatedAt = now.AddDays(-8)
                },
                new TaskItem
                {
                    Id = TaskMobileFormsId,
                    Title = "Design operations mobile forms",
                    ProjectId = ProjMobileId,
                    AssignedToEmployeeId = EmpKareemId,
                    CreatedByUserId = PmYassinUserId,
                    Status = TaskStatus.InProgress,
                    Priority = TaskPriority.Medium,
                    DueDate = now.AddDays(30),
                    EstimatedHours = 32m,
                    ActualHours = 8m,
                    CreatedAt = now.AddDays(-5),
                    UpdatedAt = now.AddDays(-2)
                },
                new TaskItem
                {
                    Id = TaskCostBaselineId,
                    Title = "Prepare cost control baseline",
                    ProjectId = ProjMobileId,
                    AssignedToEmployeeId = EmpFadyId,
                    CreatedByUserId = PmYassinUserId,
                    Status = TaskStatus.Cancelled,
                    Priority = TaskPriority.Low,
                    DueDate = now.AddDays(45),
                    EstimatedHours = 12m,
                    ActualHours = 0m,
                    CreatedAt = now.AddDays(-3),
                    UpdatedAt = now.AddDays(-1)
                });
            db.SaveChanges();
        }

        // ── Private Helpers ───────────────────────────────────

        private static int GetEmployeeIdForUser(string userId) => userId switch
        {
            DeptManagerSarahUserId => EmpSarahId,
            DeptManagerOmarUserId => EmpOmarId,
            DeptManagerLailaUserId => EmpLailaId,
            DeptManagerKareemUserId => EmpKareemId,
            PmMonaUserId => EmpMonaId,
            PmYassinUserId => EmpYassinId,
            EmployeeNadaUserId => EmpNadaId,
            EmployeeHanyUserId => EmpHanyId,
            EmployeeReemUserId => EmpReemId,
            EmployeeTamerUserId => EmpTamerId,
            EmployeeDinaUserId => EmpDinaId,
            EmployeeFadyUserId => EmpFadyId,
            _ => 0
        };

        private static Employee MakeEmployee(
            int id, string first, string last, string email,
            string position, Gender gender, int? deptId = null,
            string? applicationUserId = null) => new()
        {
            Id = id,
            FirstName = first,
            LastName = last,
            Email = email,
            PhoneNumber = "+20100000" + id,
            Position = position,
            HireDate = new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc),
            Salary = 80_000m,
            IsActive = true,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            ImageUrl = $"/images/{first.ToLower()}.jpg",
            Gender = gender,
            DepartmentId = deptId,
            ApplicationUserId = applicationUserId
        };
    }
}
