namespace Shortly.Api.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SmokeTestCollection : ICollectionFixture<SmokeTestFixture>
{
    public const string Name = "Smoke";
}
