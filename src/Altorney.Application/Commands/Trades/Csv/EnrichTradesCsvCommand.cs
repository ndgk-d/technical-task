using System.Threading.Channels;
using Altorney.Application.DTOs;
using MediatR;

namespace Altorney.Application.Commands.Trades.Csv;

public record EnrichTradesCsvCommand(
    Stream FileStream,
    Channel<EnrichedTradeDto> OutputChannel)
    : IRequest<Unit>;