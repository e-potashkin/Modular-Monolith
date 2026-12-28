using ModularMonolith.Modules.Catalog.Contracts;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Stands in for the Catalog: every product can be ordered at one price, unless a test says
/// otherwise. It keeps each question it was asked.
/// </summary>
internal sealed class FakeProductAvailabilityService : IProductAvailabilityService
{
    /// <summary>The price of every product a test said nothing about.</summary>
    public const decimal Price = 12.50m;

    private readonly Dictionary<Guid, ProductAvailability> _answers = [];
    private readonly List<IReadOnlyCollection<Guid>> _questions = [];

    /// <summary>The products of each call, in the order of the calls.</summary>
    public IReadOnlyList<IReadOnlyCollection<Guid>> Questions => _questions;

    /// <summary>Sets the answer about one product.</summary>
    /// <param name="answer">The answer, which names its product.</param>
    public void Answer(ProductAvailability answer) => _answers[answer.ProductId] = answer;

    /// <inheritdoc />
    public Task<IReadOnlyList<ProductAvailability>> CheckAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        _questions.Add(productIds);
        return Task.FromResult<IReadOnlyList<ProductAvailability>>(
            [.. productIds.Select(id => _answers.GetValueOrDefault(id) ?? new ProductAvailability.Available(id, Price))]);
    }
}
