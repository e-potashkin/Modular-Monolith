using ModularMonolith.SharedKernel.Infrastructure.Persistence;
using Aggregate = global::ModularMonolith.Modules.Orders.Domain.Order;

namespace ModularMonolith.Modules.Orders.Infrastructure;

/// <summary>Stores orders through the module's context.</summary>
/// <param name="context">The module's context.</param>
public sealed class OrderRepository(OrdersDbContext context) : Repository<Aggregate>(context);
