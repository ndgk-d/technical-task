using Altorney.Domain.Entities;
using Altorney.Domain.Repositories;

namespace Altorney.Infrastructure.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly ReaderWriterLockSlim _lock = new();
    private IReadOnlyDictionary<int, Product> _products = new Dictionary<int, Product>();
    private CancellationTokenSource _cts = new();
    
    public IReadOnlyDictionary<int, Product> GetProducts()
    {
        return _products;
    }

    public void ReplaceProducts(IReadOnlyDictionary<int, Product> products)
    {
        _lock.EnterWriteLock();
        try
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = new CancellationTokenSource();

            _products = products;
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public bool IsUpdating => _lock.IsWriteLockHeld;
    
    public CancellationToken GetCancellationToken() => _cts.Token;
}