using Microsoft.AspNetCore.Mvc;
using Northgate.Api.Contracts;
using Northgate.Api.Services;

namespace Northgate.Api.Controllers;

[ApiController]
[Route("api/quotes")]
public class QuotesController(PolicyService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<QuoteDto>> Create([FromBody] CreateQuoteRequest request, CancellationToken ct)
    {
        var quote = await service.CreateQuoteAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = quote.Id }, quote);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QuoteDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await service.GetQuoteAsync(id, ct));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<QuoteDto>> Approve(Guid id, [FromBody] ApproveQuoteRequest? request, CancellationToken ct) =>
        Ok(await service.ApproveQuoteAsync(id, request ?? new ApproveQuoteRequest(null), ct));

    [HttpPost("{id:guid}/issue")]
    public async Task<ActionResult<PolicyDetailDto>> Issue(Guid id, CancellationToken ct) =>
        Ok(await service.IssueAsync(id, ct));
}
