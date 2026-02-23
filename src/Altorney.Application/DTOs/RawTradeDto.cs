namespace Altorney.Application.DTOs;

public record RawTradeDto(
    int ProductId,
    string Date,
    string Currency,
    string Price
);