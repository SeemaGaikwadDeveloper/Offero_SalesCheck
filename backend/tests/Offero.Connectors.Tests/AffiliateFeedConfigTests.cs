using System.Text.Json;
using Offero.Connectors.AffiliateFeed;

namespace Offero.Connectors.Tests;

public class AffiliateFeedConfigTests
{
    private static List<string> Problems(string json)
    {
        AffiliateFeedConfig.Parse(JsonDocument.Parse(json).RootElement, out var problems);
        return problems;
    }

    [Fact]
    public void Valid_configuration_has_defaults()
    {
        var config = AffiliateFeedConfig.Parse(
            JsonDocument.Parse("""{"filePath":"feeds/a.csv.gz","landingUrl":"https://example.com/s"}""").RootElement, out var problems);

        problems.ShouldBeEmpty();
        config!.MinDiscountPct.ShouldBe(10);
        config.MinDiscountedProducts.ShouldBe(3);
        config.Language.ShouldBe("de");
        config.IsGzip.ShouldBeTrue();
    }

    [Theory]
    [InlineData("""{"landingUrl":"https://example.com"}""")]                                         // no source
    [InlineData("""{"filePath":"a.csv","url":"https://x.example/f.csv","landingUrl":"https://e.com"}""")] // two sources
    [InlineData("""{"filePath":"../a.csv","landingUrl":"https://example.com"}""")]
    [InlineData("""{"filePath":"/etc/a.csv","landingUrl":"https://example.com"}""")]
    [InlineData("""{"filePath":"a.exe","landingUrl":"https://example.com"}""")]
    [InlineData("""{"filePath":"C:\\feeds\\a.csv","landingUrl":"https://example.com"}""")]
    [InlineData("""{"url":"http://insecure.example/f.csv","landingUrl":"https://example.com"}""")]
    [InlineData("""{"urlSecret":"bad name!","landingUrl":"https://example.com"}""")]
    [InlineData("""{"filePath":"a.csv"}""")]                                                         // no landing page
    [InlineData("""{"filePath":"a.csv","landingUrl":"ftp://example.com"}""")]
    [InlineData("""{"filePath":"a.csv","landingUrl":"https://example.com","minDiscountPct":0}""")]
    [InlineData("""{"filePath":"a.csv","landingUrl":"https://example.com","saleType":"mega"}""")]
    [InlineData("""{"filePath":"a.csv","landingUrl":"https://example.com","saleType":"1"}""")]
    [InlineData("""{"filePath":"a.csv","landingUrl":"https://example.com","language":"fr"}""")]
    [InlineData("""{"filePath":"a.csv","landingUrl":"https://example.com","minDiscountedProducts":"3"}""")]
    public void Invalid_configurations_are_rejected(string json) =>
        Problems(json).ShouldNotBeEmpty();

    [Fact]
    public void Configuration_must_be_an_object() =>
        Problems("[]").ShouldNotBeEmpty();
}
