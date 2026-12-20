using System.Net;
using System.Text;
using System.Xml.Linq;
using Grpc.Core;
using ScmEvents.Capacity.Contracts;

namespace ScmEvents.ServiceA.Endpoints;

public static class SoapCapacityEndpoint
{
    private const string Ns = "http://scm-4078.local/capacity/soap";
    private const string Soap11Ns = "http://schemas.xmlsoap.org/soap/envelope/";

    public static IEndpointRouteBuilder MapCapacitySoap(this IEndpointRouteBuilder app)
    {
        app.MapGet("/soap/capacity", (HttpContext ctx) =>
        {
            if (!ctx.Request.Query.ContainsKey("wsdl"))
                return Results.Text("Use ?wsdl for WSDL or POST SOAP 1.1 XML.", "text/plain");

            var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}{ctx.Request.Path}";
            var wsdl = BuildWsdl(baseUrl);
            return Results.Content(wsdl, "text/xml; charset=utf-8");
        }).AllowAnonymous();

        app.MapPost("/soap/capacity", async (HttpContext ctx, CapacityService.CapacityServiceClient client) =>
        {
            using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
            var rawXml = await reader.ReadToEndAsync(ctx.RequestAborted);

            string? resourceId;
            try
            {
                var doc = XDocument.Parse(rawXml);
                resourceId = doc.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "resourceId" || e.Name.LocalName == "resource_id")
                    ?.Value?.Trim();
            }
            catch
            {
                return SoapFault("Client", "Invalid SOAP XML payload.", HttpStatusCode.BadRequest);
            }

            if (string.IsNullOrWhiteSpace(resourceId))
                return SoapFault("Client", "resourceId is required.", HttpStatusCode.BadRequest);

            try
            {
                var reply = await client.GetAvailabilityAsync(
                    new AvailabilityRequest { ResourceId = resourceId },
                    deadline: DateTime.UtcNow.AddSeconds(3),
                    cancellationToken: ctx.RequestAborted);

                var body = $@"<GetAvailabilityResponse xmlns=""{Ns}"">
  <resourceId>{Escape(reply.ResourceId)}</resourceId>
  <total>{reply.Total}</total>
  <remaining>{reply.Remaining}</remaining>
</GetAvailabilityResponse>";
                return SoapEnvelope(body, HttpStatusCode.OK);
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                return SoapFault("Client", $"Unknown resource '{resourceId}': {ex.Status.Detail}", HttpStatusCode.BadRequest);
            }
            catch (RpcException ex)
            {
                return SoapFault("Server", $"Capacity service unavailable ({ex.StatusCode}).", HttpStatusCode.ServiceUnavailable);
            }
        }).AllowAnonymous();

        return app;
    }

    private static IResult SoapEnvelope(string innerBody, HttpStatusCode status)
    {
        var xml = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<soap:Envelope xmlns:soap=""{Soap11Ns}"">
  <soap:Body>
    {innerBody}
  </soap:Body>
</soap:Envelope>";
        return Results.Content(xml, "text/xml; charset=utf-8", statusCode: (int)status);
    }

    private static IResult SoapFault(string code, string message, HttpStatusCode status)
    {
        var fault = $@"<soap:Fault>
  <faultcode>{Escape(code)}</faultcode>
  <faultstring>{Escape(message)}</faultstring>
</soap:Fault>";
        return SoapEnvelope(fault, status);
    }

    private static string Escape(string s) => System.Security.SecurityElement.Escape(s) ?? string.Empty;

    private static string BuildWsdl(string location) => $@"<?xml version=""1.0"" encoding=""utf-8""?>
<definitions xmlns=""http://schemas.xmlsoap.org/wsdl/""
             xmlns:tns=""{Ns}""
             xmlns:soap=""http://schemas.xmlsoap.org/wsdl/soap/""
             xmlns:xsd=""http://www.w3.org/2001/XMLSchema""
             targetNamespace=""{Ns}""
             name=""CapacitySoapService"">
  <types>
    <xsd:schema targetNamespace=""{Ns}"">
      <xsd:element name=""GetAvailabilityRequest"">
        <xsd:complexType><xsd:sequence><xsd:element name=""resourceId"" type=""xsd:string""/></xsd:sequence></xsd:complexType>
      </xsd:element>
      <xsd:element name=""GetAvailabilityResponse"">
        <xsd:complexType><xsd:sequence>
          <xsd:element name=""resourceId"" type=""xsd:string""/>
          <xsd:element name=""total"" type=""xsd:int""/>
          <xsd:element name=""remaining"" type=""xsd:int""/>
        </xsd:sequence></xsd:complexType>
      </xsd:element>
    </xsd:schema>
  </types>
  <portType name=""CapacitySoapPortType"">
    <operation name=""GetAvailability""/>
  </portType>
  <binding name=""CapacitySoap11Binding"" type=""tns:CapacitySoapPortType"">
    <soap:binding transport=""http://schemas.xmlsoap.org/soap/http""/>
    <operation name=""GetAvailability"">
      <soap:operation soapAction=""{Ns}/GetAvailability""/>
    </operation>
  </binding>
  <service name=""CapacitySoapService"">
    <port name=""CapacitySoap11Port"" binding=""tns:CapacitySoap11Binding"">
      <soap:address location=""{Escape(location)}""/>
    </port>
  </service>
</definitions>";
}
