using Altorney.Application.Commands.Products.Csv;
using Altorney.Domain.Entities;
using Altorney.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Altorney.Tests.Unit.Commands;

public class UploadProductsCsvCommandHandlerTests
{
    private static Stream ToCsvStream(string content) =>
        new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));

    private static (UploadProductsCsvCommandHandler handler, Mock<IProductRepository> repoMock) BuildSut()
    {
        var repoMock = new Mock<IProductRepository>();
        var handler = new UploadProductsCsvCommandHandler(
            repoMock.Object,
            NullLogger<UploadProductsCsvCommandHandler>.Instance);
        return (handler, repoMock);
    }

    [Fact]
    public async Task Handle_loads_all_valid_products_into_repository()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName\n1,Treasury Bills\n2,REPO Domestic\n3,Currency Options";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        captured.Should().NotBeNull().And.HaveCount(3);
        captured![1].ProductName.Should().Be("Treasury Bills");
        captured[2].ProductName.Should().Be("REPO Domestic");
        captured[3].ProductName.Should().Be("Currency Options");
    }

    [Fact]
    public async Task Handle_skips_header_line_and_does_not_count_it_as_product()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName\n5,OTC Index Option";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        captured.Should().HaveCount(1);
        captured!.Should().ContainKey(5);
    }

    [Fact]
    public async Task Handle_substitutes_missing_product_name_when_name_is_empty()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName\n7,";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        captured![7].ProductName.Should().Be("Missing Product Name");
    }

    [Fact]
    public async Task Handle_ignores_malformed_rows_without_throwing()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName\nBAD_ROW\n2,Valid Product";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        captured.Should().HaveCount(1);
        captured!.Should().ContainKey(2);
    }

    [Fact]
    public async Task Handle_still_calls_ReplaceProducts_with_empty_dict_for_all_header_csv()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        repoMock.Verify(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()), Times.Once);
        captured.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_does_not_add_duplicate_product_ids_and_keeps_first_occurrence()
    {
        var (handler, repoMock) = BuildSut();
        var csv = "productId,productName\n1,First Product\n1,Duplicate Product";
        IReadOnlyDictionary<int, Product>? captured = null;
        repoMock.Setup(r => r.ReplaceProducts(It.IsAny<IReadOnlyDictionary<int, Product>>()))
                .Callback<IReadOnlyDictionary<int, Product>>(d => captured = d);

        await handler.Handle(new UploadProductsCsvCommand(ToCsvStream(csv)), CancellationToken.None);

        captured.Should().HaveCount(1);
        captured![1].ProductName.Should().Be("First Product");
    }
}
