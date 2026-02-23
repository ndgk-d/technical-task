using System.Threading.Channels;
using Altorney.Application.Commands.Trades.Csv;
using Altorney.Application.DTOs;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Altorney.Api.Controllers.v1;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
public class TradesController(IMediator mediator, ILogger<TradesController> logger) : ControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly ILogger<TradesController> _logger = logger;

    [HttpPost("enrich")]
    [Produces("text/csv")]
    [Consumes("text/csv")]
    [RequestSizeLimit(long.MaxValue)]
    public async Task<IActionResult> Enrich(CancellationToken cancellationToken)
    {
        if (!Request.Body.CanRead)
        {
            _logger.LogWarning("Trade enrichment request rejected: request body is not readable");
            return BadRequest("No request body found.");
        }

        var outputChannel = Channel.CreateUnbounded<EnrichedTradeDto>();

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var mediatorTask = _mediator.Send(new EnrichTradesCsvCommand(
            Request.Body,
            outputChannel), linkedCts.Token);

        var writer = new StreamWriter(Response.Body);

        var consumer = Task.Run(async () =>
        {
            await writer.WriteLineAsync("date,productName,currency,price");
            await foreach (var enriched in outputChannel.Reader.ReadAllAsync(linkedCts.Token))
            {
                var line = $"{enriched.Date},{enriched.ProductName},{enriched.Currency},{enriched.Price}";
                await writer.WriteLineAsync(line);
                await writer.FlushAsync(linkedCts.Token);
            }
        }, linkedCts.Token);

        try
        {
            await mediatorTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Trade enrichment pipeline failed — cancelling output stream");
            await linkedCts.CancelAsync();
            throw;
        }

        await consumer;

        _logger.LogInformation("Trade enrichment response streamed successfully");
        return new EmptyResult();
    }
}
