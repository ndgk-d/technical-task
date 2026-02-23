using System.Threading.Channels;
using Altorney.Application.Commands.Trades.Csv;
using Altorney.Application.DTOs;
using Altorney.Domain.Entities;
using Altorney.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Altorney.Tests.Unit.Commands;

public class EnrichTradesCsvCommandHandlerTests
{
    private static Stream ToCsvStream(string content) =>
        new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));

    private static Mock<IProductRepository> BuildRepoMock(
        Dictionary<int, Product> products,
        bool isUpdating = false)
    {
        var mock = new Mock<IProductRepository>();
        mock.Setup(r => r.GetProducts()).Returns(products);
        mock.Setup(r => r.IsUpdating).Returns(isUpdating);
        mock.Setup(r => r.GetCancellationToken()).Returns(CancellationToken.None);
        return mock;
    }

    private static EnrichTradesCsvCommandHandler BuildSut(Mock<IProductRepository> repoMock) =>
        new(repoMock.Object, NullLogger<EnrichTradesCsvCommandHandler>.Instance);

    private static async Task<List<EnrichedTradeDto>> CollectOutputAsync(
        string csvContent,
        Dictionary<int, Product> products)
    {
        var repoMock = BuildRepoMock(products);
        var handler = BuildSut(repoMock);
        var outputChannel = Channel.CreateUnbounded<EnrichedTradeDto>();
        var command = new EnrichTradesCsvCommand(ToCsvStream(csvContent), outputChannel);

        await handler.Handle(command, CancellationToken.None);

        var results = new List<EnrichedTradeDto>();
        await foreach (var item in outputChannel.Reader.ReadAllAsync())
            results.Add(item);
        return results;
    }

    [Fact]
    public async Task Handle_throws_when_no_products_are_loaded()
    {
        var repoMock = BuildRepoMock([]);
        var handler = BuildSut(repoMock);
        var outputChannel = Channel.CreateUnbounded<EnrichedTradeDto>();
        var command = new EnrichTradesCsvCommand(ToCsvStream("date,productId,currency,price"), outputChannel);

        var act = () => handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*No products loaded*");
    }

    [Fact]
    public async Task Handle_enriches_trade_with_correct_product_name()
    {
        var csv = "date,productId,currency,price\n20250101,1,EUR,100.00";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "Treasury Bills Domestic") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().HaveCount(1);
        results[0].ProductName.Should().Be("Treasury Bills Domestic");
        results[0].Date.Should().Be("20250101");
        results[0].Currency.Should().Be("EUR");
        results[0].Price.Should().Be("100.00");
    }

    [Fact]
    public async Task Handle_uses_missing_product_name_when_productId_not_in_catalogue()
    {
        var csv = "date,productId,currency,price\n20250101,999,USD,50.00";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "Some Product") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().HaveCount(1);
        results[0].ProductName.Should().Be("Missing Product Name");
    }

    [Fact]
    public async Task Handle_discards_row_with_invalid_date_format()
    {
        var csv = "date,productId,currency,price\nBADDATE,1,EUR,100.00\n20250101,1,GBP,200.00";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "Product One") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().HaveCount(1);
        results[0].Date.Should().Be("20250101");
    }

    [Fact]
    public async Task Handle_discards_row_with_date_in_wrong_format_but_valid_date_value()
    {
        var csv = "date,productId,currency,price\n2025-01-01,1,EUR,100.00";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "P") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().BeEmpty("ISO format dates must be rejected");
    }

    [Fact]
    public async Task Handle_discards_malformed_rows_that_cannot_be_parsed()
    {
        var csv = "date,productId,currency,price\nBAD_ROW\n20250101,1,EUR,100.00";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "Product") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().HaveCount(1);
    }

    [Fact]
    public async Task Handle_produces_no_output_for_empty_csv_body_after_header()
    {
        var csv = "date,productId,currency,price\n";
        var products = new Dictionary<int, Product> { [1] = new Product(1, "Product") };

        var results = await CollectOutputAsync(csv, products);

        results.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_enriches_multiple_trades_in_one_request()
    {
        var csv = """
            date,productId,currency,price
            20250101,1,EUR,10.00
            20250101,2,EUR,20.00
            20250101,3,EUR,30.00
            """;
        var products = new Dictionary<int, Product>
        {
            [1] = new Product(1, "Treasury Bills Domestic"),
            [2] = new Product(2, "Corporate Bonds Domestic"),
            [3] = new Product(3, "REPO Domestic"),
        };

        var results = await CollectOutputAsync(csv, products);

        results.Should().HaveCount(3);
        results.Select(r => r.ProductName).Should().BeEquivalentTo(
            "Treasury Bills Domestic", "Corporate Bonds Domestic", "REPO Domestic");
    }
}
