using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Northgate.Api.Contracts;
using Northgate.Api.Data;
using Northgate.Api.Errors;
using Northgate.Domain;

namespace Northgate.Tests;

public class ApiFlowTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebApplicationFactory<Program> _factory;

    public ApiFlowTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll(typeof(DbContextOptions<NorthgateDbContext>));
                services.RemoveAll(typeof(NorthgateDbContext));
                services.AddDbContext<NorthgateDbContext>(o =>
                    o.UseSqlite($"Data Source=test-{Guid.NewGuid():N}.db"));
                services.RemoveAll(typeof(TimeProvider));
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 4, 4, 12, 0, 0, TimeSpan.Zero)));
            });
        });
    }

    [Fact]
    public async Task Quote_issue_endorse_cancel_flow()
    {
        var client = _factory.CreateClient();
        var start = new DateOnly(2026, 4, 10);

        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Acme Office", BusinessType.Office, 200_000m, start), _json);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);
        Assert.Equal(240.00m, quote.AnnualPremium);
        Assert.False(quote.RequiresReview);
        Assert.Equal(QuoteStatus.Draft, quote.Status);

        var issue = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        var policy = await issue.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);
        Assert.Equal(240.00m, policy.PremiumInForce);
        Assert.Single(policy.PremiumMovements);

        var endorse = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/endorsements",
            new CreateEndorsementRequest(300_000m, new DateOnly(2026, 6, 1), "Increase cover"), _json);
        Assert.Equal(HttpStatusCode.OK, endorse.StatusCode);
        policy = await endorse.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);
        Assert.Equal(360.00m, policy.PremiumInForce);
        Assert.Equal(2, policy.Versions.Count);
        Assert.Equal(2, policy.PremiumMovements.Count);

        var cancel = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2026, 8, 1), "Closed"), _json);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        policy = await cancel.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);
        Assert.Equal(PolicyDisplayStatus.Cancelled, policy.Status);
        Assert.Equal(0m, policy.PremiumInForce);
        Assert.Equal(3, policy.PremiumMovements.Count);

        var blocked = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/endorsements",
            new CreateEndorsementRequest(350_000m, new DateOnly(2026, 9, 1), "Nope"), _json);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var error = await blocked.Content.ReadFromJsonAsync<ApiErrorResponse>(_json);
        Assert.Equal("POLICY_CANCELLED", error!.Code);
    }

    [Fact]
    public async Task Pending_review_blocks_issue_until_approved()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Hot Grill", BusinessType.Restaurant, 80_000m, new DateOnly(2026, 4, 10)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);
        Assert.True(quote.RequiresReview);
        Assert.Equal(QuoteStatus.PendingReview, quote.Status);

        var blocked = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        var approved = await client.PostAsJsonAsync($"/api/quotes/{quote.Id}/approve",
            new ApproveQuoteRequest("Looks fine"), _json);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
    }

    [Fact]
    public async Task Invalid_start_date_returns_validation_error()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Late", BusinessType.Office, 100_000m, new DateOnly(2025, 1, 1)), _json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(_json);
        Assert.Equal("VALIDATION_ERROR", error!.Code);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
