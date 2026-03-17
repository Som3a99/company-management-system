using ERP.PL.Controllers;
using ERP.PL.Services;
using ERP.PL.ViewModels.Employee;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using System.Security.Claims;

namespace Tests.Controllers;

/// <summary>
/// Unit tests for DepartmentManagerHrController.
/// Tests Index, Assign, and Remove actions under various claim scenarios.
/// </summary>
public class DepartmentManagerHrControllerTests
{
    private readonly Mock<IDepartmentManagerHrService> _service = new();
    private readonly DepartmentManagerHrController _controller;

    public DepartmentManagerHrControllerTests()
    {
        _controller = new DepartmentManagerHrController(_service.Object);
        SetUser("mgr-1", "mgr@test.com", managedDeptId: 10);
    }

    private void SetUser(string userId, string email, int? managedDeptId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Role, "DepartmentManager")
        };
        if (managedDeptId.HasValue)
            claims.Add(new Claim("ManagedDepartmentId", managedDeptId.Value.ToString()));

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };
        _controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        _controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
    }

    // ── Index ──

    [Fact]
    public async Task Index_WithManagedDeptId_ReturnsView()
    {
        _service.Setup(s => s.GetDepartmentEmployeesAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<EmployeeViewModel>());
        _service.Setup(s => s.GetUnassignedEmployeesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<EmployeeViewModel>());

        var result = await _controller.Index(CancellationToken.None);

        result.Should().BeOfType<ViewResult>();
    }

    [Fact]
    public async Task Index_WithoutManagedDeptId_ReturnsForbid()
    {
        SetUser("mgr-2", "mgr2@test.com", managedDeptId: null);

        var result = await _controller.Index(CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Index_PopulatesViewBagWithEmployeeLists()
    {
        var deptEmployees = new List<EmployeeViewModel>
        {
            new() { Id = 1, FirstName = "John", LastName = "Doe" }
        };
        var unassigned = new List<EmployeeViewModel>
        {
            new() { Id = 2, FirstName = "Jane", LastName = "Smith" }
        };

        _service.Setup(s => s.GetDepartmentEmployeesAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(deptEmployees);
        _service.Setup(s => s.GetUnassignedEmployeesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(unassigned);

        await _controller.Index(CancellationToken.None);

        ((IReadOnlyList<EmployeeViewModel>)_controller.ViewBag.DepartmentEmployees)
            .Should().HaveCount(1);
        ((IReadOnlyList<EmployeeViewModel>)_controller.ViewBag.UnassignedEmployees)
            .Should().HaveCount(1);
    }

    // ── Assign ──

    [Fact]
    public async Task Assign_WithManagedDeptId_CallsServiceAndRedirects()
    {
        _service.Setup(s => s.AssignEmployeeAsync(5, 10, "mgr-1", "mgr@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((true, "Employee assigned successfully."));

        var result = await _controller.Assign(5, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
        _controller.TempData["SuccessMessage"].Should().Be("Employee assigned successfully.");
    }

    [Fact]
    public async Task Assign_ServiceFails_SetsErrorMessage()
    {
        _service.Setup(s => s.AssignEmployeeAsync(5, 10, "mgr-1", "mgr@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((false, "Employee is already in a department."));

        var result = await _controller.Assign(5, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>();
        _controller.TempData["ErrorMessage"].Should().Be("Employee is already in a department.");
    }

    [Fact]
    public async Task Assign_WithoutManagedDeptId_ReturnsForbid()
    {
        SetUser("mgr-2", "mgr2@test.com", managedDeptId: null);

        var result = await _controller.Assign(5, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }

    // ── Remove ──

    [Fact]
    public async Task Remove_WithManagedDeptId_CallsServiceAndRedirects()
    {
        _service.Setup(s => s.RemoveEmployeeAsync(5, 10, "mgr-1", "mgr@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((true, "Employee removed from department."));

        var result = await _controller.Remove(5, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>()
            .Which.ActionName.Should().Be("Index");
        _controller.TempData["SuccessMessage"].Should().Be("Employee removed from department.");
    }

    [Fact]
    public async Task Remove_ServiceFails_SetsErrorMessage()
    {
        _service.Setup(s => s.RemoveEmployeeAsync(5, 10, "mgr-1", "mgr@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((false, "Employee not found in this department."));

        var result = await _controller.Remove(5, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>();
        _controller.TempData["ErrorMessage"].Should().Be("Employee not found in this department.");
    }

    [Fact]
    public async Task Remove_WithoutManagedDeptId_ReturnsForbid()
    {
        SetUser("mgr-2", "mgr2@test.com", managedDeptId: null);

        var result = await _controller.Remove(5, CancellationToken.None);

        result.Should().BeOfType<ForbidResult>();
    }
}
