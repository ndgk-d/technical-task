using Altorney.Application.DTOs;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Channels;
using Altorney.Application.Parsers.Csv;
using Altorney.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Altorney.Application.Commands.Trades.Csv;

public class EnrichTradesCsvCommandHandler(
    IProductRepository productRepository,
    ILogger<EnrichTradesCsvCommandHandler> logger)
    : IRequestHandler<EnrichTradesCsvCommand, Unit>
{
    private readonly IProductRepository _productRepository = productRepository;
    private readonly ILogger<EnrichTradesCsvCommandHandler> _logger = logger;

    public async Task<Unit> Handle(EnrichTradesCsvCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting trade enrichment");

        if (_productRepository.IsUpdating)
        {
            _logger.LogWarning("Trade enrichment aborted: product repository is currently being updated");
            throw new InvalidOperationException("Products are being updated.");
        }

        var products = _productRepository.GetProducts();

        if (products.Count == 0)
        {
            _logger.LogWarning("Trade enrichment aborted: no products are loaded in the repository");
            throw new InvalidOperationException("No products loaded into the system.");
        }

        _logger.LogDebug("Product catalogue contains {ProductCount} entries", products.Count);

        var abortToken = _productRepository.GetCancellationToken();
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, abortToken);

        var inputChannel = Channel.CreateBounded<RawTradeDto>(
            new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.Wait });

        var outputChannel = request.OutputChannel;

        var producer = Task.Run(async () =>
        {
            using var reader = new StreamReader(request.FileStream);

            var headerLine = await reader.ReadLineAsync(linkedCts.Token);

            if (headerLine is null)
            {
                _logger.LogError("Trade CSV stream is empty — no header line found");
                throw new InvalidOperationException("CSV file is empty.");
            }

            string? line;
            while ((line = await reader.ReadLineAsync(linkedCts.Token)) is not null)
            {
                linkedCts.Token.ThrowIfCancellationRequested();

                if (!CsvParser.TryParseTrade(line, out var rawTrade))
                {
                    _logger.LogError(
                        "Failed to parse trade row at line");
                    continue;
                }
                
                await inputChannel.Writer.WriteAsync(rawTrade!, linkedCts.Token);
            }

            inputChannel.Writer.Complete();
            _logger.LogDebug("Producer finished");
        }, linkedCts.Token);

        var consumers = Enumerable.Range(0, Environment.ProcessorCount)
            .Select(_ => Task.Run(async () =>
            {
                await foreach (var trade in inputChannel.Reader.ReadAllAsync(linkedCts.Token))
                {
                    linkedCts.Token.ThrowIfCancellationRequested();

                    if (!DateTime.TryParseExact(
                            trade.Date, "yyyyMMdd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out var parsedDate))
                    {
                        _logger.LogError(
                            "Invalid date format for trade with ProductId {ProductId} — value '{DateValue}' does not match yyyyMMdd; row discarded",
                            trade.ProductId, trade.Date);
                        continue;
                    }

                    string productName;
                    if (products.TryGetValue(trade.ProductId, out var product))
                    {
                        productName = product.ProductName;
                    }
                    else
                    {
                        productName = "Missing Product Name";
                    }

                    var enriched = new EnrichedTradeDto(
                        parsedDate.ToString("yyyyMMdd"),
                        productName,
                        trade.Currency,
                        trade.Price);

                    await outputChannel.Writer.WriteAsync(enriched, linkedCts.Token);
                }
            }, linkedCts.Token))
            .ToList();

        await Task.WhenAll(producer, Task.WhenAll(consumers));

        outputChannel.Writer.Complete();

        _logger.LogInformation("Trade enrichment completed");

        return Unit.Value;
    }
}