using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace API.HealthChecks;

// Small JSON body for health endpoints: overall status plus each check's status.
// Exception details are never included.
public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description
            })
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}
