using Microsoft.AspNetCore.Server.Kestrel.Core;
using ScmEvents.ServiceB;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(new Microsoft.Extensions.FileProviders.PhysicalFileProvider(AppContext.BaseDirectory), "assignment-config.json", optional: false, reloadOnChange: false);

var assignment = builder.Configuration.GetSection("Assignment").Get<AssignmentConfig>()
                 ?? throw new InvalidOperationException("Missing 'Assignment' section in assignment-config.json");

// gRPC needs HTTP/2. Without TLS this is h2c: acceptable only for isolated local/dev/cluster-internal use.
// Binds to loopback unless Listen__Any=true (set inside containers/Kubernetes only).
var port = builder.Configuration.GetValue("Listen:Port", 5002);
var any = builder.Configuration.GetValue("Listen:Any", false);
builder.WebHost.ConfigureKestrel(k =>
{
    void Http2(ListenOptions l) => l.Protocols = HttpProtocols.Http2;
    if (any) k.ListenAnyIP(port, Http2); else k.ListenLocalhost(port, Http2);
});

builder.Services.AddSingleton(new CapacityStore(assignment.Resources));
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<CapacityGrpcService>();
app.Run();

