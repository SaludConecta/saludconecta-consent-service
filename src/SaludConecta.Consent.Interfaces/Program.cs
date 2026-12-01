using System.Text.Json.Serialization;
using SaludConecta.Consent.Application;
using SaludConecta.Consent.Infrastructure;
using SaludConecta.Consent.Infrastructure.Persistence;
using SaludConecta.Consent.Interfaces.Configuration;
using SaludConecta.Consent.Interfaces.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetailsWithCorrelation();
builder.Services.AddConsentAuthentication(builder.Configuration);
builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehavior();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddHealthChecks().AddDbContextCheck<ConsentDbContext>("database");

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

// Static Swagger UI is served before authorization: the fallback policy would otherwise block it.
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "SaludConecta Consent & Traceability v1");
    options.RoutePrefix = "swagger";
});

app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi().AllowAnonymous();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

await app.RunAsync();

/// <summary>Entry point (public for WebApplicationFactory in integration tests).</summary>
public partial class Program;
