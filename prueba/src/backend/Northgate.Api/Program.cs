using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Northgate.Api.Data;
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

builder.Services.AddControllers()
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
