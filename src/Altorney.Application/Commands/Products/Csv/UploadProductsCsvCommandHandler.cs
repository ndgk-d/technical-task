using Altorney.Application.Parsers.Csv;
using Altorney.Domain.Entities;
using Altorney.Domain.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Altorney.Application.Commands.Products.Csv;

public class UploadProductsCsvCommandHandler(
    IProductRepository productRepository,
    ILogger<UploadProductsCsvCommandHandler> logger)
    : IRequestHandler<UploadProductsCsvCommand, Unit>
{
    private readonly IProductRepository _productRepository = productRepository;
    private readonly ILogger<UploadProductsCsvCommandHandler> _logger = logger;

    public async Task<Unit> Handle(UploadProductsCsvCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting product catalogue upload from CSV");

        var products = new Dictionary<int, Product>();
        var skippedHeader = false;

        using var reader = new StreamReader(request.FileStream);

        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
        {
            if (!CsvParser.TryParseProduct(line, out var rawProduct))
            {
                if (!skippedHeader)
                {
                    skippedHeader = true;
                    _logger.LogDebug("Skipping CSV header line: {Header}", line);
                    continue;
                }

                _logger.LogError(
                    "Failed to parse product at line");
                continue;
            }

            skippedHeader = true;

            var productName = string.IsNullOrWhiteSpace(rawProduct!.ProductName)
                ? "Missing Product Name"
                : rawProduct.ProductName;

            if (!products.TryAdd(rawProduct.ProductId, new Product(rawProduct.ProductId, productName)))
            {
                _logger.LogError(
                    "Duplicate ProductId {ProductId} encountered — entry ignored",
                    rawProduct.ProductId);
            }
        }

        _productRepository.ReplaceProducts(products);

        _logger.LogInformation(
            "Product catalogue upload complete — loaded: {Loaded}",products.Count);

        return Unit.Value;
    }
}