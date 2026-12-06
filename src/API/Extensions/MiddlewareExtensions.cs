using API.Configuration;
using API.HealthChecks;
using API.Middleware;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace API.Extensions;

public static class MiddlewareExtensions
{
    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<CorsOptions>(config.GetSection(CorsOptions.SectionName));
        services.AddCors();
        services.AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
            .Configure<IOptions<CorsOptions>>((cors, allowed) =>
                cors.AddDefaultPolicy(p => p
                    .WithOrigins(allowed.Value.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)));
        return services;
    }

    public static IServiceCollection AddApiHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<MongoDbHealthCheck>("mongodb", tags: new[] { "ready" });
        return services;
    }

    // Request pipeline in the order from plan section 16.
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();   // 1. unique id per request
        app.UseExceptionHandler();                       //    clean error responses

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }
        else
        {
            app.UseHsts();                               // 2. transport security
        }
        app.UseHttpsRedirection();
        app.UseCors();

        app.UseRateLimiter();                            // 3. abuse protection
        app.UseAuthentication();                         // 4. establish principal
        app.UseAuthorization();

        return app;
    }

    // /health = the process is up (no dependencies). /health/ready = dependencies reachable.
    public static WebApplication MapApiHealthChecks(this WebApplication app)
    {
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponseWriter.WriteAsync
        }).AllowAnonymous().DisableRateLimiting();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = HealthResponseWriter.WriteAsync
        }).AllowAnonymous().DisableRateLimiting();

        return app;
    }
}
