using Microsoft.AspNetCore.Mvc;
using Northgate.Api.Contracts;
using Northgate.Api.Services;
using Northgate.Domain;

namespace Northgate.Api.Controllers;

[ApiController]
[Route("api/policies")]
public class PoliciesController(PolicyService service) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PolicyDetailDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await service.GetPolicyAsync(id, ct));

    [HttpGet]
    public async Task<ActionResult<PagedResult<PolicySummaryDto>>> Search(
        [FromQuery] string? q,
        [FromQuery] PolicyDisplayStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default) =>
        Ok(await service.SearchAsync(q, status, page, pageSize, ct));

    [HttpPost("{id:guid}/endorsements")]
    public async Task<ActionResult<PolicyDetailDto>> Endorse(
        Guid id, [FromBody] CreateEndorsementRequest request, CancellationToken ct) =>
        Ok(await service.EndorseAsync(id, request, ct));

    [HttpPost("{id:guid}/cancellations")]
    public async Task<ActionResult<PolicyDetailDto>> Cancel(
        Guid id, [FromBody] CreateCancellationRequest request, CancellationToken ct) =>
        Ok(await service.CancelAsync(id, request, ct));
}
