using Altorney.Domain.Entities;

namespace Altorney.Domain.Repositories;

public interface IProductRepository
{
    IReadOnlyDictionary<int, Product> GetProducts();
    void ReplaceProducts(IReadOnlyDictionary<int, Product> products);
    bool IsUpdating { get; }
    CancellationToken GetCancellationToken();
}