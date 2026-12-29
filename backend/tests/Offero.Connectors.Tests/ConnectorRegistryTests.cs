using Offero.Connectors.Abstractions;

namespace Offero.Connectors.Tests;

public class ConnectorRegistryTests
{
    private sealed class FakeConnector(string type) : ISaleConnector
    {
        public string Type => type;
        public string DisplayName => type;
        public ConnectorCapabilities Capabilities => ConnectorCapabilities.None;
        public string ConfigurationSchemaJson => "{}";

#pragma warning disable CS1998 // async iterator without await: intentionally yields nothing
        public async IAsyncEnumerable<RawSaleItem> FetchAsync(
            ConnectorContext context,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield break;
        }
#pragma warning restore CS1998
    }

    [Fact]
    public void Finds_connectors_by_type_case_insensitively()
    {
        var registry = new ConnectorRegistry([new FakeConnector("affiliate-feed")]);

        registry.Find("Affiliate-Feed").ShouldNotBeNull();
        registry.Find("scraper").ShouldBeNull();
        registry.All.Count.ShouldBe(1);
    }

    [Fact]
    public void Rejects_duplicate_connector_types() =>
        Should.Throw<InvalidOperationException>(() =>
            new ConnectorRegistry([new FakeConnector("x"), new FakeConnector("X")]));
}
