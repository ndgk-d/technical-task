using Altorney.Domain.Entities;
using Altorney.Infrastructure.Repositories;
using FluentAssertions;
using Xunit;

namespace Altorney.Tests.Unit.Infrastructure;

public class ProductRepositoryTests
{
    private static Dictionary<int, Product> BuildProducts(params (int id, string name)[] pairs) =>
        pairs.ToDictionary(p => p.id, p => new Product(p.id, p.name));

    [Fact]
    public void GetProducts_returns_empty_dictionary_before_any_upload()
    {
        var repo = new ProductRepository();

        repo.GetProducts().Should().BeEmpty();
    }

    [Fact]
    public void ReplaceProducts_makes_new_products_available_via_GetProducts()
    {
        var repo = new ProductRepository();
        var products = BuildProducts((1, "Treasury Bills"), (2, "REPO Domestic"));

        repo.ReplaceProducts(products);

        var result = repo.GetProducts();
        result.Should().HaveCount(2);
        result[1].ProductName.Should().Be("Treasury Bills");
        result[2].ProductName.Should().Be("REPO Domestic");
    }

    [Fact]
    public void ReplaceProducts_overwrites_previously_loaded_products()
    {
        var repo = new ProductRepository();
        repo.ReplaceProducts(BuildProducts((1, "Old Product")));

        repo.ReplaceProducts(BuildProducts((99, "New Product")));

        var result = repo.GetProducts();
        result.Should().HaveCount(1);
        result.Should().ContainKey(99);
        result.Should().NotContainKey(1);
    }

    [Fact]
    public void IsUpdating_returns_false_when_no_write_lock_is_held()
    {
        var repo = new ProductRepository();

        repo.IsUpdating.Should().BeFalse();
    }

    [Fact]
    public void GetCancellationToken_returns_non_cancelled_token_initially()
    {
        var repo = new ProductRepository();

        repo.GetCancellationToken().IsCancellationRequested.Should().BeFalse();
    }

    [Fact]
    public void ReplaceProducts_cancels_previous_token_so_in_flight_enrichments_can_abort()
    {
        var repo = new ProductRepository();
        var tokenBefore = repo.GetCancellationToken();

        repo.ReplaceProducts(BuildProducts((1, "Some Product")));

        tokenBefore.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void GetCancellationToken_returns_fresh_non_cancelled_token_after_replace()
    {
        var repo = new ProductRepository();
        repo.ReplaceProducts(BuildProducts((1, "Product A")));

        var tokenAfter = repo.GetCancellationToken();

        tokenAfter.IsCancellationRequested.Should().BeFalse();
    }

    [Fact]
    public void ReplaceProducts_is_thread_safe_under_concurrent_writes()
    {
        var repo = new ProductRepository();
        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(() =>
        {
            var products = BuildProducts((i, $"Product {i}"));
            repo.ReplaceProducts(products);
        })).ToArray();

        var act = () => Task.WaitAll(tasks);

        act.Should().NotThrow();
        repo.GetProducts().Should().NotBeNull();
    }

    [Fact]
    public void GetProducts_is_thread_safe_under_concurrent_reads()
    {
        var repo = new ProductRepository();
        repo.ReplaceProducts(BuildProducts((1, "X"), (2, "Y")));

        var tasks = Enumerable.Range(0, 50).Select(_ => Task.Run(() => repo.GetProducts())).ToArray();

        Task.WaitAll(tasks);
        tasks.Select(t => t.Result).Should().AllSatisfy(d => d.Should().HaveCount(2));
    }
}
