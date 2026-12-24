using Parcels.Api.Features.ParcelSearch;
using Parcels.Api.Shared.Controllers;
using Parcels.Api.Shared.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = ApiSecurity.MaxRequestBodyBytes;
});

builder.Services.AddApiControllers();
builder.Services.AddApiSecurity();
builder.Services.AddParcelSearch();
builder.Services.AddHealthChecks();
builder.Services.AddApiTelemetry(builder.Configuration);

var app = builder.Build();

if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Parcels")))
{
    throw new InvalidOperationException("ConnectionStrings:Parcels is required.");
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException bad
        ? bad.StatusCode
        : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseSecurityHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi.yaml", "Parcels API"));
}
else
{
    app.UseHsts();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseRequestTimeouts();

app.MapControllers();
app.MapHealthChecks("/health")
    .WithMetadata(new HttpMethodMetadata([HttpMethods.Get]))
    .AllowAnonymous()
    .DisableRateLimiting();

if (app.Environment.IsDevelopment())
{
    app.MapGet("/openapi.yaml", () => Results.File(
            Path.Combine(AppContext.BaseDirectory, "openapi.yaml"), "application/yaml"))
        .AllowAnonymous();
}

app.Run();
