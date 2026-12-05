using System.Net;
using System.Net.Http.Json;
using System.Text;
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
                var connectionString = $"Data Source=test-{Guid.NewGuid():N}.db";
                services.RemoveAll(typeof(DbContextOptions<NorthgateDbContext>));
                services.RemoveAll(typeof(NorthgateDbContext));
                services.AddDbContext<NorthgateDbContext>(o => o.UseSqlite(connectionString));
                services.RemoveAll(typeof(TimeProvider));
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 4, 4, 12, 0, 0, TimeSpan.Zero)));
            });
        });
    }

    [Fact]
    public async Task Quote_issue_endorse_cancel_flow()
    {
        var client = _factory.CreateClient();
        var start = new DateOnly(2026, 4, 4);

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
            new CreateEndorsementRequest(300_000m, new DateOnly(2026, 4, 4), "Increase cover"), _json);
        Assert.Equal(HttpStatusCode.OK, endorse.StatusCode);
        policy = await endorse.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);
        Assert.Equal(360.00m, policy.PremiumInForce);
        Assert.Equal(2, policy.Versions.Count);
        Assert.Equal(2, policy.PremiumMovements.Count);

        var cancel = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2026, 4, 4), "Closed"), _json);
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
        await AssertErrorContractAsync(blocked, HttpStatusCode.Conflict, "QUOTE_PENDING_REVIEW");

        var approved = await client.PostAsJsonAsync($"/api/quotes/{quote.Id}/approve",
            new ApproveQuoteRequest("Looks fine"), _json);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
    }

    [Fact]
    public async Task Concurrent_issue_requests_create_only_one_policy()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Concurrent Shop", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 10)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var attempts = await Task.WhenAll(
            client.PostAsync($"/api/quotes/{quote.Id}/issue", null),
            client.PostAsync($"/api/quotes/{quote.Id}/issue", null));

        Assert.Equal(1, attempts.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, attempts.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        var conflict = attempts.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        var error = await conflict.Content.ReadFromJsonAsync<ApiErrorResponse>(_json);
        Assert.Equal("QUOTE_ALREADY_ISSUED", error!.Code);

        var search = await client.GetAsync("/api/policies?q=Concurrent%20Shop&pageSize=10");
        var result = await search.Content.ReadFromJsonAsync<PagedResult<PolicySummaryDto>>(_json);
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task Cancellation_on_last_term_day_refunds_one_day()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Last Day Business", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 10)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issue = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        var policy = await issue.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        var cancel = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2027, 4, 9), "Last day cancellation"), _json);

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var cancelled = await cancel.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(cancelled);
        Assert.Equal(PolicyDisplayStatus.Active, cancelled.Status);
        Assert.Equal(240m, cancelled.PremiumInForce);
        Assert.Equal(-0.66m, Assert.Single(cancelled.PremiumMovements,
            movement => movement.Type == PremiumMovementType.Cancellation).Amount);

        var clock = Assert.IsType<FixedTimeProvider>(_factory.Services.GetRequiredService<TimeProvider>());
        clock.SetUtcNow(new DateTimeOffset(2027, 4, 9, 12, 0, 0, TimeSpan.Zero));
        var afterEffectiveDate = await client.GetAsync($"/api/policies/{policy.Id}");
        var applied = await afterEffectiveDate.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(applied);
        Assert.Equal(PolicyDisplayStatus.Cancelled, applied.Status);
        Assert.Equal(0m, applied.PremiumInForce);
    }

    [Fact]
    public async Task Future_endorsement_is_applied_when_effective_date_arrives()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Future Endorse", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 4)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        var policy = await issued.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        var endorse = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/endorsements",
            new CreateEndorsementRequest(300_000m, new DateOnly(2026, 6, 1), "Future increase"), _json);
        Assert.Equal(HttpStatusCode.OK, endorse.StatusCode);

        var scheduled = await endorse.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(scheduled);
        Assert.Equal(200_000m, scheduled.CurrentInsuredValue);
        Assert.Equal(240m, scheduled.PremiumInForce);

        var clock = Assert.IsType<FixedTimeProvider>(_factory.Services.GetRequiredService<TimeProvider>());
        clock.SetUtcNow(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

        var effective = await client.GetAsync($"/api/policies/{policy.Id}");
        var applied = await effective.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(applied);
        Assert.Equal(300_000m, applied.CurrentInsuredValue);
        Assert.Equal(360m, applied.PremiumInForce);
    }

    [Fact]
    public async Task Future_cancellation_keeps_policy_active_until_effective_date()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Future Cancel", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 4)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        var policy = await issued.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        var cancel = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2026, 6, 1), "Future closure"), _json);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        var scheduled = await cancel.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(scheduled);
        Assert.Equal(PolicyDisplayStatus.Active, scheduled.Status);
        Assert.Equal(240m, scheduled.PremiumInForce);

        var clock = Assert.IsType<FixedTimeProvider>(_factory.Services.GetRequiredService<TimeProvider>());
        clock.SetUtcNow(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));

        var effective = await client.GetAsync($"/api/policies/{policy.Id}");
        var applied = await effective.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(applied);
        Assert.Equal(PolicyDisplayStatus.Cancelled, applied.Status);
        Assert.Equal(0m, applied.PremiumInForce);
    }

    [Fact]
    public async Task Due_cancellation_is_visible_in_cancelled_search()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Due Cancel Search", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 4)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        var policy = await issued.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2026, 5, 1), "Closure"), _json);

        var clock = Assert.IsType<FixedTimeProvider>(_factory.Services.GetRequiredService<TimeProvider>());
        clock.SetUtcNow(new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero));

        var search = await client.GetAsync("/api/policies?q=Due%20Cancel%20Search&status=Cancelled&page=1&pageSize=10");
        var result = await search.Content.ReadFromJsonAsync<PagedResult<PolicySummaryDto>>(_json);
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(PolicyDisplayStatus.Cancelled, Assert.Single(result.Items).Status);
    }

    [Fact]
    public async Task Effective_date_before_term_start_returns_validation_error()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Future Term", BusinessType.Office, 200_000m, new DateOnly(2026, 5, 1)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        var policy = await issued.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        var response = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/endorsements",
            new CreateEndorsementRequest(300_000m, new DateOnly(2026, 4, 20), "Too early"), _json);

        await AssertErrorContractAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Future_endorsement_blocks_future_cancellation()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Scheduled Conflict", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 4)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var issued = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        var policy = await issued.Content.ReadFromJsonAsync<PolicyDetailDto>(_json);
        Assert.NotNull(policy);

        await client.PostAsJsonAsync($"/api/policies/{policy.Id}/endorsements",
            new CreateEndorsementRequest(300_000m, new DateOnly(2026, 6, 1), "Future increase"), _json);

        var cancel = await client.PostAsJsonAsync($"/api/policies/{policy.Id}/cancellations",
            new CreateCancellationRequest(new DateOnly(2026, 7, 1), "Future closure"), _json);

        await AssertErrorContractAsync(cancel, HttpStatusCode.Conflict, "POLICY_SCHEDULED_CHANGE");
    }

    [Fact]
    public async Task Invalid_start_date_returns_validation_error()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Late", BusinessType.Office, 100_000m, new DateOnly(2025, 1, 1)), _json);
        var error = await AssertErrorContractAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Contains(error.Details, detail => detail.Field == "startDate");
    }

    [Fact]
    public async Task Missing_required_dto_field_returns_standard_validation_error()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/quotes", new
        {
            businessType = BusinessType.Office,
            insuredValue = 100_000m,
            startDate = new DateOnly(2026, 4, 10)
        }, _json);

        var error = await AssertErrorContractAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Contains(error.Details, detail => detail.Field == "businessName");
    }

    [Fact]
    public async Task Invalid_model_binding_returns_standard_validation_error()
    {
        var client = _factory.CreateClient();
        using var content = new StringContent(
            "{\"businessName\":\"Acme\",\"businessType\":\"Office\",\"insuredValue\":\"not-a-number\",\"startDate\":\"2026-04-10\"}",
            Encoding.UTF8,
            "application/json");

        var response = await client.PostAsync("/api/quotes", content);

        var error = await AssertErrorContractAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Contains(error.Details, detail => detail.Field == "insuredValue");
        Assert.All(error.Details, detail => Assert.Equal("The field is required or its value is invalid.", detail.Message));
    }

    [Fact]
    public async Task Out_of_range_value_returns_standard_validation_error()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Acme Office", BusinessType.Office, 5_000m, new DateOnly(2026, 4, 10)), _json);

        var error = await AssertErrorContractAsync(response, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        Assert.Contains(error.Details, detail => detail.Field == "insuredValue");
    }

    [Fact]
    public async Task Missing_policy_returns_standard_not_found_error()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync($"/api/policies/{Guid.NewGuid()}");

        await AssertErrorContractAsync(response, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Reissuing_quote_returns_standard_conflict_error()
    {
        var client = _factory.CreateClient();
        var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
            "Acme Office", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 10)), _json);
        var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
        Assert.NotNull(quote);

        var firstIssue = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, firstIssue.StatusCode);

        var secondIssue = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);

        await AssertErrorContractAsync(secondIssue, HttpStatusCode.Conflict, "QUOTE_ALREADY_ISSUED");
    }

    private async Task<ApiErrorResponse> AssertErrorContractAsync(
        HttpResponseMessage response, HttpStatusCode expectedStatus, string expectedCode)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var json = await response.Content.ReadAsStringAsync();
        var error = JsonSerializer.Deserialize<ApiErrorResponse>(json, _json);
        Assert.NotNull(error);
        Assert.Equal(expectedCode, error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.NotNull(error.Details);
        Assert.DoesNotContain("StackTrace", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Exception", json, StringComparison.OrdinalIgnoreCase);
        return error;
    }

    [Fact]
    public async Task Expired_policy_search_filters_before_paging_and_reports_total()
    {
        var client = _factory.CreateClient();
        for (var index = 1; index <= 12; index++)
        {
            var create = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest(
                $"Business {index:D2}", BusinessType.Office, 200_000m, new DateOnly(2026, 4, 10)), _json);
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var quote = await create.Content.ReadFromJsonAsync<QuoteDto>(_json);
            Assert.NotNull(quote);

            var issue = await client.PostAsync($"/api/quotes/{quote.Id}/issue", null);
            Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        }

        var clock = Assert.IsType<FixedTimeProvider>(_factory.Services.GetRequiredService<TimeProvider>());
        clock.SetUtcNow(new DateTimeOffset(2027, 4, 10, 12, 0, 0, TimeSpan.Zero));

        var firstPageResponse = await client.GetAsync("/api/policies?status=Expired&page=1&pageSize=10");
        var firstPage = await firstPageResponse.Content.ReadFromJsonAsync<PagedResult<PolicySummaryDto>>(_json);
        Assert.NotNull(firstPage);
        Assert.Equal(12, firstPage.TotalCount);
        Assert.Equal(10, firstPage.Items.Count);
        Assert.All(firstPage.Items, item => Assert.Equal(PolicyDisplayStatus.Expired, item.Status));

        var secondPageResponse = await client.GetAsync("/api/policies?status=Expired&page=2&pageSize=10");
        var secondPage = await secondPageResponse.Content.ReadFromJsonAsync<PagedResult<PolicySummaryDto>>(_json);
        Assert.NotNull(secondPage);
        Assert.Equal(12, secondPage.TotalCount);
        Assert.Equal(2, secondPage.Items.Count);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    }
}
