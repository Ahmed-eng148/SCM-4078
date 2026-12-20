using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ScmEvents.Capacity.Contracts;
using ScmEvents.ServiceA;
using ScmEvents.ServiceA.Services;
using ScmEvents.ServiceA.Swagger;
using ScmEvents.ServiceA.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(new Microsoft.Extensions.FileProviders.PhysicalFileProvider(AppContext.BaseDirectory), "assignment-config.json", optional: false, reloadOnChange: false);

var assignment = builder.Configuration.GetSection("Assignment").Get<AssignmentConfig>()
                 ?? throw new InvalidOperationException("Missing 'Assignment' section in assignment-config.json");
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwt.Key ?? "") < 32)
    throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 bytes. Supply it at runtime, e.g. env var Jwt__Key.");

// REST/SOAP/WebSocket use HTTP/1.1. Binds to loopback unless Listen__Any=true (containers/Kubernetes only).
var port = builder.Configuration.GetValue("Listen:Port", 5001);
var any = builder.Configuration.GetValue("Listen:Any", false);
builder.WebHost.ConfigureKestrel(k =>
{
    void Http1(ListenOptions l) => l.Protocols = HttpProtocols.Http1;
    if (any) k.ListenAnyIP(port, Http1); else k.ListenLocalhost(port, Http1);
});

builder.Services.AddSingleton(assignment);
builder.Services.AddGrpcClient<CapacityService.CapacityServiceClient>(o =>
    o.Address = new Uri(builder.Configuration["CapacityService:Address"] ?? "http://localhost:5002"))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        EnableMultipleHttp2Connections = true,
        PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
        KeepAlivePingDelay = TimeSpan.FromSeconds(60),
        KeepAlivePingTimeout = TimeSpan.FromSeconds(30)
    });
builder.Services.AddSingleton<BookingEventHub>();
builder.Services.AddSingleton<BookingService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep claim names as issued ("role", "sub")
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization(o =>
    o.AddPolicy("AdminOnly", p => p.RequireAuthenticatedUser().RequireRole("admin")));

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = $"SCM-{assignment.Number} Booking API",
        Version = "v1",
        Description = $"{assignment.Project}. Business rule: max {assignment.BusinessRuleLimit} seats per booking."
    });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste a token from tools/gen_token.py"
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }]
            = Array.Empty<string>()
    });
    o.SchemaFilter<ExamplesSchemaFilter>();
});

var app = builder.Build();

app.UseSwagger();       // /swagger/v1/swagger.json  (export a copy to docs/openapi.json for the repo)
app.UseSwaggerUI();     // /swagger
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapCapacitySoap();
app.MapBookingWebSocket();

app.Run();

public partial class Program { } // lets integration tests use WebApplicationFactory<Program>




