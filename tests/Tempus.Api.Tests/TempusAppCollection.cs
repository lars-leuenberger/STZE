using Tempus.TestSupport;

namespace Tempus.Api.Tests;

[CollectionDefinition(Name)]
public sealed class TempusAppCollection : ICollectionFixture<TempusAppFixture>
{
    public const string Name = "Tempus app";
}
