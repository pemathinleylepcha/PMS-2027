using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PMS.Application.Common.Abstractions;
using PMS.Domain.Appraisals;

namespace PMS.Api.Controllers;

/// <summary>
/// Unauthenticated diagnostics used by smoke tests, deployment checks and the frontend bootstrap.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/system")]
[Tags("System")]
public sealed class SystemController(IClock clock) : ControllerBase
{
    /// <summary>Identifies the running build.</summary>
    [HttpGet("info")]
    [ProducesResponseType<SystemInfoResponse>(StatusCodes.Status200OK)]
    public ActionResult<SystemInfoResponse> GetInfo()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

        return Ok(new SystemInfoResponse(
            Name: "PMS-2027 API",
            Version: version,
            Environment: HttpContext.RequestServices
                .GetRequiredService<IWebHostEnvironment>().EnvironmentName,
            ServerTimeUtc: clock.UtcNow));
    }

    /// <summary>
    /// Returns the appraisal state machine so the frontend can render allowed actions
    /// without duplicating the rules.
    /// </summary>
    [HttpGet("appraisal-states")]
    [ProducesResponseType<IReadOnlyList<AppraisalStateResponse>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AppraisalStateResponse>> GetAppraisalStates()
    {
        var states = Enum.GetValues<AppraisalStatus>()
            .Select(status => new AppraisalStateResponse(
                Status: status.ToString(),
                Value: (int)status,
                IsTerminal: AppraisalWorkflow.IsTerminal(status),
                NextStates: AppraisalWorkflow.NextStates(status).Select(next => next.ToString()).ToArray()))
            .ToArray();

        return Ok(states);
    }
}

/// <summary>Build and environment identity for the running API.</summary>
public sealed record SystemInfoResponse(string Name, string Version, string Environment, DateTimeOffset ServerTimeUtc);

/// <summary>One node of the appraisal state machine.</summary>
public sealed record AppraisalStateResponse(string Status, int Value, bool IsTerminal, IReadOnlyList<string> NextStates);
