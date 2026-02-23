using MediatR;

namespace Altorney.Application.Commands.Products.Csv;

public record UploadProductsCsvCommand(Stream FileStream) : IRequest<Unit>;