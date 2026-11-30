// SAMPLE: delete this file when you build your own module.
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace ModularMonolith.Modules.Orders.ApiTests;

/// <summary>
/// Wraps an in-memory query so EF's async operators can run over it. The handler reads through
/// those operators, which refuse a plain in-memory query.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
/// <param name="inner">The query wrapped.</param>
internal sealed class AsyncQueryable<T>(IQueryable<T> inner) : IOrderedQueryable<T>, IAsyncQueryProvider
{
    public Type ElementType => inner.ElementType;

    public Expression Expression => inner.Expression;

    public IQueryProvider Provider => this;

    public IQueryable CreateQuery(Expression expression) => inner.Provider.CreateQuery(expression);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
        new AsyncQueryable<TElement>(inner.Provider.CreateQuery<TElement>(expression));

    public object? Execute(Expression expression) => inner.Provider.Execute(expression);

    public TResult Execute<TResult>(Expression expression) => inner.Provider.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken)
    {
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var result = typeof(IQueryProvider)
            .GetMethod(nameof(IQueryProvider.Execute), 1, [typeof(Expression)])!
            .MakeGenericMethod(resultType)
            .Invoke(inner.Provider, [expression]);

        return (TResult)typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, [result])!;
    }

    public IEnumerator<T> GetEnumerator() => inner.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
