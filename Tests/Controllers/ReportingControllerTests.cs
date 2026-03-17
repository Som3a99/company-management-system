using ERP.BLL.DTOs;
using ERP.BLL.Interfaces;
using ERP.BLL.Reporting.Dtos;
using ERP.BLL.Reporting.Interfaces;
using ERP.DAL.Models;
using ERP.PL.Controllers;
using ERP.PL.ViewModels.Reporting;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

public class ReportingControllerTests
{
    private readonly Mock<IReportingService> _reportingService = new();
    private readonly Mock<IReportJobService> _reportJobService = new();
    private readonly Mock<IReportExportService> _exportService = new();
    private readonly Mock<ICacheService> _cacheService = new();
    private readonly Mock<IAiNarrativeService> _aiNarrativeService = new();
    private readonly Mock<IAuditAnomalyService> _anomalyService = new();
    private readonly Mock<IExecutiveDigestService> _digestService = new();
    private readonly Mock<ILogger<ReportingController>> _logger = new();
    private readonly ReportingController _controller;

    public ReportingControllerTests()
    {
        _controller = new ReportingController(
            _reportingService.Object, _reportJobService.Object, _exportService.Object,
            _cacheService.Object, _aiNarrativeService.Object, _anomalyService.Object,
            _digestService.Object, _logger.Object);

        SetUser("ceo-1", "CEO");
    }

    private void SetUser(string userId, string role, string? claimType = null, string? claimValue = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, $"{userId}@test.com"),
            new(ClaimTypes.Role, role)
        };
        if (claimType != null && claimValue != null)
            claims.Add(new Claim(claimType, claimValue));

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
    }

    // ── Index ──

    [Fact]
    public async Task Index_CEO_ReturnsViewResult()
    {
        _reportingService.Setup(s => s.GetTaskReportAsync(It.IsAny<ReportRequestDto>(), null, null))
            .ReturnsAsync(new List<TaskReportRowDto>());
        _reportingService.Setup(s => s.GetProjectReportAsync(It.IsAny<ReportRequestDto>(), null, null))
            .ReturnsAsync(new List<ProjectReportRowDto>());
        _aiNarrativeService.Setup(s => s.GenerateSummaryAsync(It.IsAny<ReportSummaryInput>()))
            .ReturnsAsync("Summary");

        var result = await _controller.Index(new ReportFilterViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Index_DeptManagerWithoutClaim_ReturnsForbid()
    {
        SetUser("mgr-1", "DepartmentManager"); // No ManagedDepartmentId claim

        var result = await _controller.Index(new ReportFilterViewModel());

        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Index_DeptManagerWithClaim_ReturnsView()
    {
        SetUser("mgr-1", "DepartmentManager", "ManagedDepartmentId", "5");
        _reportingService.Setup(s => s.GetTaskReportAsync(It.IsAny<ReportRequestDto>(), 5, null))
            .ReturnsAsync(new List<TaskReportRowDto>());
        _reportingService.Setup(s => s.GetProjectReportAsync(It.IsAny<ReportRequestDto>(), 5, null))
            .ReturnsAsync(new List<ProjectReportRowDto>());

        var result = await _controller.Index(new ReportFilterViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── Department ──

    [Fact]
    public async Task Department_CEO_ReturnsViewResult()
    {
        _reportingService.Setup(s => s.GetDepartmentReportAsync(It.IsAny<ReportRequestDto>(), null))
            .ReturnsAsync(new List<DepartmentReportRowDto>());

        var result = await _controller.Department(new ReportFilterViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── Audit ──

    [Fact]
    public async Task Audit_CEO_ReturnsViewResult()
    {
        _reportingService.Setup(s => s.GetAuditReportAsync(It.IsAny<ReportRequestDto>()))
            .ReturnsAsync(new List<AuditReportRowDto>());

        var result = await _controller.Audit(new ReportFilterViewModel());

        result.Should().BeOfType<ViewResult>();
    }

    // ── EstimationAccuracy ──

    [Fact]
    public async Task EstimationAccuracy_CEO_ReturnsViewResult()
    {
        _reportingService.Setup(s => s.GetEstimateAccuracyAsync(null))
            .ReturnsAsync(new List<EmployeeEstimateAccuracy>());

        var result = await _controller.EstimationAccuracy();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Jobs ──

    [Fact]
    public async Task Jobs_ReturnsViewWithJobsAndPresets()
    {
        _reportJobService.Setup(s => s.GetUserJobsAsync("ceo-1")).ReturnsAsync(new List<ReportJob>());
        _reportJobService.Setup(s => s.GetUserPresetsAsync("ceo-1")).ReturnsAsync(new List<ReportPreset>());

        var result = await _controller.Jobs();

        result.Should().BeOfType<ViewResult>();
    }

    // ── QueueJob ──

    [Fact]
    public async Task QueueJob_CEO_RedirectsToJobs()
    {
        _reportJobService.Setup(s => s.EnqueueJobAsync("ceo-1", ReportType.Tasks, ReportFileFormat.Pdf, It.IsAny<ReportRequestDto>()))
            .ReturnsAsync(1);

        var model = new ReportJobRequestViewModel
        {
            ReportType = ReportType.Tasks,
            Format = ReportFileFormat.Pdf,
            Filters = new ReportFilterViewModel()
        };

        var result = await _controller.QueueJob(model);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Jobs");
    }

    // ── SavePreset ──

    [Fact]
    public async Task SavePreset_CEO_RedirectsToJobs()
    {
        _reportJobService.Setup(s => s.SavePresetAsync("ceo-1", "My Preset", ReportType.Tasks, It.IsAny<ReportRequestDto>()))
            .Returns(Task.CompletedTask);

        var model = new ReportPresetCreateViewModel
        {
            Name = "My Preset",
            ReportType = ReportType.Tasks,
            Filters = new ReportFilterViewModel()
        };

        var result = await _controller.SavePreset(model);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Jobs");
    }

    // ── LoadPreset ──

    [Fact]
    public async Task LoadPreset_NotFound_Returns404()
    {
        _reportJobService.Setup(s => s.GetUserPresetsAsync("ceo-1"))
            .ReturnsAsync(new List<ReportPreset>());

        var result = await _controller.LoadPreset(999);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ── ExportTasks ──

    [Fact]
    public async Task ExportTasks_CEO_ReturnsFileResult()
    {
        _reportingService.Setup(s => s.GetTaskReportAsync(It.IsAny<ReportRequestDto>(), null, null))
            .ReturnsAsync(new List<TaskReportRowDto>());
        _exportService.Setup(s => s.Export(
            It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<IReadOnlyList<string>>(),
            It.IsAny<IReadOnlyList<IReadOnlyList<string?>>>(),
            It.IsAny<ExportFormat>(), It.IsAny<string?>()))
            .Returns(new ExportResult { FileBytes = new byte[] { 1, 2, 3 }, ContentType = "text/csv", FileName = "tasks.csv" });

        var result = await _controller.ExportTasks(new ReportFilterViewModel { Export = ReportExportFormat.Csv });

        result.Should().BeOfType<FileContentResult>();
    }

    // ── Anomalies ──

    [Fact]
    public async Task Anomalies_CEO_ReturnsViewResult()
    {
        _anomalyService.Setup(s => s.DetectAnomaliesAsync(24))
            .ReturnsAsync(new List<AuditAnomalyFlag>());

        var result = await _controller.Anomalies();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Anomalies_ServiceThrows_ReturnsEmptyView()
    {
        _anomalyService.Setup(s => s.DetectAnomaliesAsync(24))
            .ThrowsAsync(new Exception("fail"));

        var result = await _controller.Anomalies();

        result.Should().BeOfType<ViewResult>();
    }

    // ── Digest ──

    [Fact]
    public async Task Digest_CEO_ReturnsViewResult()
    {
        _digestService.Setup(s => s.PrepareDigestAsync())
            .ReturnsAsync(new WeeklyDigestData());

        var result = await _controller.Digest();

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Digest_ServiceThrows_ReturnsDefaultView()
    {
        _digestService.Setup(s => s.PrepareDigestAsync())
            .ThrowsAsync(new Exception("fail"));

        var result = await _controller.Digest();

        result.Should().BeOfType<ViewResult>();
    }
}
