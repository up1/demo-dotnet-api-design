using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Parcels.Api.Shared.Services;

public static class Telemetry
{
    /// <summary>
    /// Adds OpenTelemetry tracing (incoming HTTP requests + Npgsql/EF Core DB calls),
    /// exported over OTLP. Only enabled when OTEL_EXPORTER_OTLP_ENDPOINT is set, so
    /// tests and local runs without a collector are unaffected.
    /// </summary>
    public static IServiceCollection AddApiTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return services;
        }

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(
                configuration["OTEL_SERVICE_NAME"] ?? "parcels-api"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => context.Request.Path != "/health")
                .AddSource("Npgsql")
                .AddOtlpExporter());

        return services;
    }
}
