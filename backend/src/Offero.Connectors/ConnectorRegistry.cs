using Offero.Connectors.Abstractions;

namespace Offero.Connectors;

public interface IConnectorRegistry
{
    IReadOnlyCollection<ISaleConnector> All { get; }

    ISaleConnector? Find(string type);
}

internal sealed class ConnectorRegistry : IConnectorRegistry
{
    private readonly Dictionary<string, ISaleConnector> _byType;

    public ConnectorRegistry(IEnumerable<ISaleConnector> connectors)
    {
        _byType = new Dictionary<string, ISaleConnector>(StringComparer.OrdinalIgnoreCase);
        foreach (var connector in connectors)
        {
            if (!_byType.TryAdd(connector.Type, connector))
            {
                throw new InvalidOperationException($"Duplicate connector type '{connector.Type}'.");
            }
        }
    }

    public IReadOnlyCollection<ISaleConnector> All => _byType.Values;

    public ISaleConnector? Find(string type) => _byType.GetValueOrDefault(type);
}
