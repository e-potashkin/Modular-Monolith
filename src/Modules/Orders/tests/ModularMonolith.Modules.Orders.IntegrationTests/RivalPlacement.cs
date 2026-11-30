using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModularMonolith.Modules.Orders.Domain.Entities;
using ModularMonolith.Modules.Orders.Infrastructure.Persistence;

namespace ModularMonolith.Modules.Orders.IntegrationTests;

/// <summary>
/// Commits a rival placement for the same reference just before this attempt's own insert, once.
/// It stands in for the other half of a race, deterministically — the losing attempt then meets a
/// real unique violation rather than a simulated one.
/// <para>
/// It lives beside the tests rather than inside one of them because both the handler suite and the
/// recovery suite need it, and they needed it as twins first: the rule that the rival commits
/// through a context of its own was written twice and could as easily have been fixed once.
/// </para>
/// </summary>
/// <param name="reference">The caller reference the rival takes.</param>
/// <param name="lines">The lines the rival's order carries.</param>
/// <param name="owesFollowUp">Whether the rival's order is stored already owing follow-up work.</param>
internal sealed class RivalPlacement(
    string reference,
    IReadOnlyCollection<OrderLine> lines,
    bool owesFollowUp = false)
    : SaveChangesInterceptor
{
    /// <summary>Gets a value indicating whether the rival has committed yet.</summary>
    public bool Fired { get; private set; }

    /// <summary>Gets the identifier of the order the rival stored.</summary>
    public Guid RivalId { get; private set; }

    /// <summary>Adds this interceptor to the module's context.</summary>
    /// <param name="services">The test host's services.</param>
    public void Register(IServiceCollection services) =>
        services.AddDbContext<OrdersDbContext>(options => options.AddInterceptors(this));

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var inserting = eventData.Context!.ChangeTracker.Entries<Order>()
            .Any(entry => entry.State == EntityState.Added && entry.Entity.Reference == reference);

        if (!Fired && inserting)
        {
            Fired = true;

            // A context with no interceptors, on its own connection: it commits for real.
            await using var rival = OrdersDatabase.NewContext();
            var order = Order.Place(reference, lines, PlaceOrderHarness.Now).Value;
            if (owesFollowUp)
            {
                order.MarkFollowUpPending();
            }

            rival.Set<Order>().Add(order);
            await rival.SaveChangesAsync(cancellationToken);
            RivalId = order.Id;
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
