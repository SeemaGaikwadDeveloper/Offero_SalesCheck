using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Offero.Connectors.Abstractions;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>
/// Reads a retailer's affiliate product feed (CSV, e.g. from Awin or a Google Shopping export) and
/// reports one sale campaign when enough products are reduced. Feeds are licensed data: an admin
/// must record that the affiliate programme's terms allow this use before the source can run.
/// </summary>
public sealed class AffiliateFeedConnector(
    IHttpClientFactory httpClientFactory,
    IOptions<ImportsOptions> options,
    TimeProvider time,
    ILogger<AffiliateFeedConnector> logger) : ISaleConnector
{
    public const string TypeName = "affiliate-feed";
    public const string HttpClientName = "offero-connectors";

    public string Type => TypeName;

    public string DisplayName => "Affiliate product feed (CSV)";

    public ConnectorCapabilities Capabilities => ConnectorCapabilities.UsesHttp | ConnectorCapabilities.RequiresTermsReview;

    public string ConfigurationSchemaJson => """
        {
          "type": "object",
          "properties": {
            "filePath": { "type": "string", "description": "Feed file relative to the feed folder (Imports:FeedDirectory)." },
            "url": { "type": "string", "format": "uri", "description": "https address of the feed (no keys in it)." },
            "urlSecret": { "type": "string", "description": "Name of a configured secret holding the feed address (Imports:Secrets:<name>)." },
            "landingUrl": { "type": "string", "format": "uri", "description": "Public sale page shoppers can check." },
            "minDiscountPct": { "type": "integer", "minimum": 1, "maximum": 90, "default": 10 },
            "minDiscountedProducts": { "type": "integer", "minimum": 1, "default": 3 },
            "saleType": { "enum": ["seasonal", "midSeason", "clearance", "flash", "other"], "description": "Leave empty to detect it from the promotion text." },
            "channel": { "enum": ["online", "inStore", "both"], "default": "online" },
            "language": { "enum": ["de", "en"], "default": "de" },
            "merchantName": { "type": "string", "description": "Only use rows of this merchant (multi-merchant feeds)." }
          },
          "required": ["landingUrl"]
        }
        """;

    public string ExampleConfigurationJson => """
        {
          "filePath": "nordlicht-sample.csv",
          "landingUrl": "https://example.com/sample/nordlicht-mode/sale",
          "minDiscountPct": 10,
          "minDiscountedProducts": 3,
          "channel": "online",
          "language": "de"
        }
        """;

    public IReadOnlyList<string> ValidateConfiguration(JsonElement configuration)
    {
        AffiliateFeedConfig.Parse(configuration, out var problems);
        if (problems.Count == 0
            && configuration.TryGetProperty("urlSecret", out var secret) && secret.ValueKind == JsonValueKind.String
            && !options.Value.Secrets.ContainsKey(secret.GetString()!))
        {
            problems.Add($"The secret '{secret.GetString()}' is not configured (Imports:Secrets:{secret.GetString()}).");
        }
        return problems;
    }

    public async IAsyncEnumerable<RawSaleItem> FetchAsync(ConnectorContext context, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var config = AffiliateFeedConfig.Parse(context.Configuration, out var problems)
                     ?? throw new InvalidOperationException(string.Join(" ", problems));
        var now = time.GetUtcNow();

        var raw = await OpenAsync(config, cancellationToken);
        Stream decoded = config.IsGzip ? new GZipStream(raw, CompressionMode.Decompress) : raw;
        await using (var stream = new LimitedReadStream(decoded, options.Value.MaxFeedBytes)) // limit counts decompressed bytes
        {
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var lineProblems = new List<string>();
            var item = CampaignBuilder.Build(FeedParser.Parse(reader, lineProblems), config, context.RetailerName, now, out var stats);
            logger.LogInformation(
                "Affiliate feed for {DataSourceId}: {Products} products, {Discounted} discounted, {Implausible} implausible, {Skipped} rows skipped",
                context.DataSourceId, stats.ProductsInFeed, stats.DiscountedProducts, stats.ImplausibleDiscounts, lineProblems.Count);
            if (item is not null)
            {
                yield return item;
            }
        }
    }

    private async Task<Stream> OpenAsync(AffiliateFeedConfig config, CancellationToken ct)
    {
        if (config.FilePath is { } relative)
        {
            var root = options.Value.ResolveFeedDirectory();
            var full = Path.GetFullPath(Path.Combine(root, relative));
            if (!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("filePath points outside the feed folder.");
            }
            if (!File.Exists(full))
            {
                throw new FileNotFoundException($"Feed file '{relative}' not found in the feed folder.");
            }
            return File.OpenRead(full);
        }

        var url = config.Url
                  ?? (options.Value.Secrets.TryGetValue(config.UrlSecret!, out var secretUrl)
                      ? secretUrl
                      : throw new InvalidOperationException($"The secret '{config.UrlSecret}' is not configured."));
        var http = httpClientFactory.CreateClient(HttpClientName);
        var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            // Never echo the address: it may contain an API key.
            throw new HttpRequestException($"The feed server answered {(int)response.StatusCode} {response.ReasonPhrase}.");
        }
        return await response.Content.ReadAsStreamAsync(ct);
    }
}

/// <summary>Throws once more than <c>maxBytes</c> have been read, so a huge or endless feed cannot exhaust memory.</summary>
internal sealed class LimitedReadStream(Stream inner, long maxBytes) : Stream
{
    private long _read;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => _read; set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        Count(await inner.ReadAsync(buffer, cancellationToken));

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private int Count(int n)
    {
        _read += n;
        if (_read > maxBytes)
        {
            throw new InvalidDataException($"The feed is larger than the limit of {maxBytes / (1024 * 1024)} MB.");
        }
        return n;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync();
        await base.DisposeAsync();
    }
}
