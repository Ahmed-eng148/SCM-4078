namespace ScmEvents.ServiceA;

public sealed class ResourceSeed
{
    public string Id { get; set; } = "";
    public int Capacity { get; set; }
}

public sealed class AssignmentConfig
{
    public int Number { get; set; }
    public string Project { get; set; } = "";
    public int BusinessRuleLimit { get; set; }
    public List<ResourceSeed> Resources { get; set; } = new();
}

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    /// <summary>Supplied at runtime via env var Jwt__Key. Never committed.</summary>
    public string Key { get; set; } = "";
}
