using Altorney.Application.Parsers.Csv;
using FluentAssertions;
using Xunit;

namespace Altorney.Tests.Unit.Parsers;

public class CsvParserTests
{
    public class TryParseTrade
    {
        [Fact]
        public void Returns_true_and_populates_dto_for_valid_row()
        {
            var result = CsvParser.TryParseTrade("20250605,1,GBP,244.72", out var trade);

            result.Should().BeTrue();
            trade.Should().NotBeNull();
            trade!.Date.Should().Be("20250605");
            trade.ProductId.Should().Be(1);
            trade.Currency.Should().Be("GBP");
            trade.Price.Should().Be("244.72");
        }

        [Fact]
        public void Returns_true_and_trims_whitespace_around_fields()
        {
            var result = CsvParser.TryParseTrade(" 20250605 , 1 , GBP , 244.72 ", out var trade);

            result.Should().BeTrue();
            trade!.Date.Should().Be("20250605");
            trade.ProductId.Should().Be(1);
            trade.Currency.Should().Be("GBP");
            trade.Price.Should().Be("244.72");
        }

        [Fact]
        public void Returns_false_for_row_with_too_few_columns()
        {
            var result = CsvParser.TryParseTrade("20250605,1,GBP", out var trade);

            result.Should().BeFalse();
            trade.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_row_with_too_many_columns()
        {
            var result = CsvParser.TryParseTrade("20250605,1,GBP,244.72,extra", out var trade);

            result.Should().BeFalse();
            trade.Should().BeNull();
        }

        [Fact]
        public void Returns_false_when_productId_is_not_an_integer()
        {
            var result = CsvParser.TryParseTrade("20250605,ABC,GBP,244.72", out var trade);

            result.Should().BeFalse();
            trade.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_empty_string()
        {
            var result = CsvParser.TryParseTrade(string.Empty, out var trade);

            result.Should().BeFalse();
            trade.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_header_line()
        {
            var result = CsvParser.TryParseTrade("date,productId,currency,price", out var trade);

            result.Should().BeFalse();
            trade.Should().BeNull();
        }

        [Theory]
        [InlineData("20250605,0,USD,0.00")]
        [InlineData("20250605,99999,EUR,1000000.00")]
        public void Returns_true_for_valid_edge_case_product_ids(string row)
        {
            var result = CsvParser.TryParseTrade(row, out var trade);

            result.Should().BeTrue();
            trade.Should().NotBeNull();
        }
    }

    public class TryParseProduct
    {
        [Fact]
        public void Returns_true_and_populates_dto_for_valid_row()
        {
            var result = CsvParser.TryParseProduct("1,Treasury Bills Domestic", out var product);

            result.Should().BeTrue();
            product.Should().NotBeNull();
            product!.ProductId.Should().Be(1);
            product.ProductName.Should().Be("Treasury Bills Domestic");
        }

        [Fact]
        public void Returns_true_and_trims_whitespace_around_fields()
        {
            var result = CsvParser.TryParseProduct(" 5 , OTC Index Option ", out var product);

            result.Should().BeTrue();
            product!.ProductId.Should().Be(5);
            product.ProductName.Should().Be("OTC Index Option");
        }

        [Fact]
        public void Returns_false_for_row_with_only_one_column()
        {
            var result = CsvParser.TryParseProduct("1", out var product);

            result.Should().BeFalse();
            product.Should().BeNull();
        }

        [Fact]
        public void Returns_false_when_productId_is_not_an_integer()
        {
            var result = CsvParser.TryParseProduct("ABC,Some Product", out var product);

            result.Should().BeFalse();
            product.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_header_line()
        {
            var result = CsvParser.TryParseProduct("productId,productName", out var product);

            result.Should().BeFalse();
            product.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_empty_string()
        {
            var result = CsvParser.TryParseProduct(string.Empty, out var product);

            result.Should().BeFalse();
            product.Should().BeNull();
        }

        [Fact]
        public void Returns_false_for_row_with_extra_commas()
        {
            // strict 2-column split means names containing commas are rejected
            var result = CsvParser.TryParseProduct("1,Bonds,Domestic", out var product);

            result.Should().BeFalse("the current parser uses a strict 2-column split");
        }
    }
}
