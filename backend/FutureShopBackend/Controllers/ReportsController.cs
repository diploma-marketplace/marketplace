using FutureShopBackend.Application.DTO.Admin;
using FutureShopBackend.Application.DTO.Common;
using FutureShopBackend.Application.DTO.Interaction;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FutureShopBackend.Api.Controllers;

/// <summary>
/// Manages user complaints and abuse reports targeting products, reviews, or other users.
/// </summary>
[ApiController]
[Route("api/reports")]
[Authorize(Roles = "User, Company, Admin")]
[Produces("application/json")]
[ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status500InternalServerError)]
public class ReportsController(IReportService reportService) : ControllerBase
{
    /// <summary>
    /// Submits a complaint against a product listing, review, or user account (available to User, Company, and Admin roles).
    /// </summary>
    /// <param name="request">Target entity type, target ID, and complaint reason.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    [HttpPost]
    [ProducesResponseType(typeof(ReportDetailsDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportDetailsDto>> CreateReport(
        [FromBody] CreateReportRequest request,
        CancellationToken cancellationToken)
    {
        var report = await reportService.CreateReportAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, report);
    }

    /// <summary>
    /// Retrieves paginated user complaints/reports with optional status filtering (Admin role only).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(PagedResponse<ReportDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<ReportDetailsDto>>> GetReports(
        [FromQuery] ReportStatus? status,
        [FromQuery] PaginationQuery query,
        CancellationToken cancellationToken)
    {
        var reports = await reportService.GetReportsAsync(status, query, cancellationToken);
        return Ok(reports);
    }

    /// <summary>
    /// Updates the moderation status of a report (Admin role only).
    /// </summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ReportDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportDetailsDto>> UpdateReportStatus(
        int id,
        [FromBody] ResolveReportRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await reportService.UpdateReportStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
