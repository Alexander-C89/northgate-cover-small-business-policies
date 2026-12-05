using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Northgate.Api.Data;
using Northgate.Api.Errors;
using Northgate.Api.Middleware;
using Northgate.Api.Services;
using Northgate.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ReviewRulesOptions>(
    builder.Configuration.GetSection(ReviewRulesOptions.SectionName));

builder.Services.AddDbContext<NorthgateDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=northgate.db"));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PolicyService>();
builder.Services.AddHostedService<PolicyDueChangeHostedService>();

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var details = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .SelectMany(entry => entry.Value!.Errors.Select(_ =>
                {
                    var rawField = entry.Key.Split('.').LastOrDefault()?.TrimStart('$');
                    var field = string.IsNullOrWhiteSpace(rawField)
                        ? null
                        : char.ToLowerInvariant(rawField[0]) + rawField[1..];

                    return new ApiErrorDetail(field, "The field is required or its value is invalid.");
                }))
                .ToArray();

            return new BadRequestObjectResult(ApiErrorResponse.Validation(details));
        };
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
        policy.WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<NorthgateDbContext>();
    db.Database.EnsureCreated();
}

app.UseMiddleware<ExceptionMiddleware>();
app.UseCors("frontend");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();
app.Run();

public partial class Program;
