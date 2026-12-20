using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using ScmEvents.ServiceA.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ScmEvents.ServiceA.Swagger;

/// <summary>Adds request/response examples to the generated OpenAPI document.</summary>
public sealed class ExamplesSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(BookingRequest))
        {
            schema.Example = new OpenApiObject
            {
                ["resourceId"] = new OpenApiString("4078-R1"),
                ["customerName"] = new OpenApiString("Test User"),
                ["seats"] = new OpenApiInteger(2)
            };
        }
        else if (context.Type == typeof(Booking))
        {
            schema.Example = new OpenApiObject
            {
                ["id"] = new OpenApiString("3f2a9c1e7b4d4c5e8a1f0b9d6c7e5a42"),
                ["resourceId"] = new OpenApiString("4078-R1"),
                ["customerName"] = new OpenApiString("Test User"),
                ["seats"] = new OpenApiInteger(2),
                ["status"] = new OpenApiString("Active"),
                ["createdAtUtc"] = new OpenApiString("2026-12-20T10:00:00Z"),
                ["updatedAtUtc"] = new OpenApiNull()
            };
        }
    }
}
