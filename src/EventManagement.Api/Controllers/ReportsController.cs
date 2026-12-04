using System.Text;
using EventManagement.Api.Security;
using EventManagement.Application.Dtos;
using EventManagement.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = ApiRoles.OrganiserOrAdmin)]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;
    public ReportsController(IReportService reports) => _reports = reports;

    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> Dashboard(CancellationToken ct) =>
        Ok(await _reports.GetDashboardAsync(ct));

    [HttpGet("events/{id:guid}/attendance")]
    public async Task<ActionResult<AttendanceReportDto>> Attendance(Guid id, CancellationToken ct) =>
        Ok(await _reports.GetAttendanceAsync(id, ct));

    [HttpGet("events/{id:guid}/attendance.csv")]
    public async Task<IActionResult> AttendanceCsv(Guid id, CancellationToken ct)
    {
        var csv = await _reports.GetAttendanceCsvAsync(id, ct);
        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(); // BOM so Excel reads UTF-8
        return File(bytes, "text/csv", $"attendance-{id:N}.csv");
    }
}
