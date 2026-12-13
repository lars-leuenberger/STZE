using Tempus.TestSupport;

namespace Tempus.E2E.Tests;

[CollectionDefinition(Name)]
public sealed class TempusAppCollection : ICollectionFixture<TempusAppFixture>
{
    public const string Name = "Tempus app";
}
