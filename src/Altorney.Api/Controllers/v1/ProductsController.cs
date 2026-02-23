using Altorney.Application.Commands.Products.Csv;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Altorney.Api.Controllers.v1;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/[controller]")]
public class ProductsController(IMediator mediator, ILogger<ProductsController> logger) : ControllerBase
{
    private readonly IMediator _mediator = mediator;
    private readonly ILogger<ProductsController> _logger = logger;

    [HttpPost("upload")]
    [Consumes("text/csv")]
    public async Task<IActionResult> Upload(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Received product catalogue upload request from {RemoteIp}", HttpContext.Connection.RemoteIpAddress);

        if (!Request.Body.CanRead)
        {
            _logger.LogWarning("Product upload request rejected: request body is not readable");
            return BadRequest("No request body found.");
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        await _mediator.Send(new UploadProductsCsvCommand(Request.Body), linkedCts.Token);

        _logger.LogInformation("Product catalogue upload request processed successfully");
        return Ok("Products uploaded successfully.");
    }
}
