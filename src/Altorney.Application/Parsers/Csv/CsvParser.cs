using Altorney.Application.DTOs;

namespace Altorney.Application.Parsers.Csv;

public static class CsvParser
{
    public static bool TryParseTrade(string rawRow, out RawTradeDto? rawTrade)
    {
        rawTrade = null;
        
        var parts = rawRow.Split(',');

        if (parts.Length != 4)
            return false;
        
        var date = parts[0].Trim();

        if (!int.TryParse(parts[1].Trim(), out var productId))
            return false;

        var currency = parts[2].Trim();
        
        var price = parts[3].Trim();

        rawTrade = new RawTradeDto(productId, date, currency, price);

        return true;
    }
    
    public static bool TryParseProduct(string rawRow, out RawProductDto? rawProduct)
    {
        rawProduct = null;
        
        var parts = rawRow.Split(',');

        if (parts.Length != 2)
            return false;

        if (!int.TryParse(parts[0].Trim(), out var productId))
            return false;

        var productName = parts[1].Trim();
        
        rawProduct = new RawProductDto(productId, productName);

        return true;
    }
}