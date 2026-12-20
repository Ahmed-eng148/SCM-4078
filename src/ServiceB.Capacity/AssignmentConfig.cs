namespace ScmEvents.ServiceB;

public sealed class ResourceSeed
{
    public string Id { get; set; } = "";
    public int Capacity { get; set; }
}

public sealed class AssignmentConfig
{
    public int Number { get; set; }
    public List<ResourceSeed> Resources { get; set; } = new();
}
