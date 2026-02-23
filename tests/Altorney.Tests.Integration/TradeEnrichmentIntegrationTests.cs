using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Altorney.Tests.Integration;

public class TradeEnrichmentIntegrationTests : IClassFixture<WebApplicationFactory<Altorney.Api.Program>>
{
    private readonly WebApplicationFactory<Altorney.Api.Program> _factory;

    public TradeEnrichmentIntegrationTests(WebApplicationFactory<Altorney.Api.Program> factory)
    {
        _factory = factory;
    }

    private static StringContent BuildCsvContent(string csv) =>
        new(csv, Encoding.UTF8, "text/csv");

    private HttpClient CreateClient() => _factory.CreateClient();

    [Fact]
    public async Task POST_api_v1_products_upload_returns_200_for_valid_csv()
    {
        var client = CreateClient();
        var csv = "productId,productName\n1,Treasury Bills Domestic\n2,Corporate Bonds Domestic";

        var response = await client.PostAsync("/api/v1/products/upload", BuildCsvContent(csv));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task POST_api_v1_products_upload_accepts_large_product_catalogue()
    {
        var client = CreateClient();
        var sb = new StringBuilder("productId,productName\n");
        for (var i = 1; i <= 10_000; i++)
            sb.AppendLine($"{i},Product Name {i}");

        var response = await client.PostAsync("/api/v1/products/upload", BuildCsvContent(sb.ToString()));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_returns_csv_with_correct_headers_after_upload()
    {
        var client = CreateClient();

        await client.PostAsync("/api/v1/products/upload",
            BuildCsvContent("productId,productName\n1,Treasury Bills Domestic"));

        var tradeCsv = "date,productId,currency,price\n20160101,1,EUR,10.00";
        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().StartWith("date,productName,currency,price");
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_returns_enriched_row_with_product_name()
    {
        var client = CreateClient();

        await client.PostAsync("/api/v1/products/upload",
            BuildCsvContent("productId,productName\n1,Treasury Bills Domestic"));

        var tradeCsv = "date,productId,currency,price\n20160101,1,EUR,10.00";
        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Treasury Bills Domestic");
        body.Should().Contain("20160101");
        body.Should().Contain("EUR");
        body.Should().Contain("10.00");
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_returns_missing_product_name_for_unknown_productId()
    {
        var client = CreateClient();

        await client.PostAsync("/api/v1/products/upload",
            BuildCsvContent("productId,productName\n1,Some Product"));

        var tradeCsv = "date,productId,currency,price\n20160101,9999,EUR,10.00";
        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Missing Product Name");
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_discards_row_with_invalid_date_format()
    {
        var client = CreateClient();

        await client.PostAsync("/api/v1/products/upload",
            BuildCsvContent("productId,productName\n1,Treasury Bills"));

        var tradeCsv = "date,productId,currency,price\nINVALID,1,EUR,10.00\n20160101,1,EUR,20.00";
        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        var body = await response.Content.ReadAsStringAsync();
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(2, "header + 1 valid row");
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_returns_500_when_no_products_are_loaded()
    {
        var factory = new WebApplicationFactory<Altorney.Api.Program>();
        var client = factory.CreateClient();

        var tradeCsv = "date,productId,currency,price\n20160101,1,EUR,10.00";
        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_handles_multiple_trades_correctly()
    {
        var client = CreateClient();

        await client.PostAsync("/api/v1/products/upload",
            BuildCsvContent("productId,productName\n1,Treasury Bills Domestic\n2,Corporate Bonds Domestic\n3,REPO Domestic"));

        var tradeCsv = """
            date,productId,currency,price
            20160101,1,EUR,10
            20160101,2,EUR,20.1
            20160101,3,EUR,30.34
            """;

        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        var body = await response.Content.ReadAsStringAsync();
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Should().HaveCount(4, "header + 3 data rows");
        body.Should().Contain("Treasury Bills Domestic");
        body.Should().Contain("Corporate Bonds Domestic");
        body.Should().Contain("REPO Domestic");
    }

    [Fact]
    public async Task POST_api_v1_products_upload_with_wrong_content_type_returns_415()
    {
        var client = CreateClient();
        var content = new StringContent("productId,productName\n1,Test", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/products/upload", content);

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task POST_api_v1_trades_enrich_with_wrong_content_type_returns_415()
    {
        var client = CreateClient();
        var content = new StringContent("date,productId,currency,price\n20160101,1,EUR,10", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/trades/enrich", content);

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Full_workflow_upload_products_then_enrich_trades_returns_correct_output()
    {
        var client = CreateClient();

        var productCsv = """
            productId,productName
            1,Treasury Bills Domestic
            2,Corporate Bonds Domestic
            3,REPO Domestic
            4,Interest rate swaps International
            """;
        await client.PostAsync("/api/v1/products/upload", BuildCsvContent(productCsv));

        var tradeCsv = """
            date,productId,currency,price
            20160101,1,EUR,10
            20160101,2,EUR,20.1
            20160101,3,EUR,30.34
            20160101,11,EUR,35.34
            """;

        var response = await client.PostAsync("/api/v1/trades/enrich", BuildCsvContent(tradeCsv));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();

        body.Should().Contain("Treasury Bills Domestic");
        body.Should().Contain("Corporate Bonds Domestic");
        body.Should().Contain("REPO Domestic");
        body.Should().Contain("Missing Product Name");
    }
}
