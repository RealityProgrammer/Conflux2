using Microsoft.EntityFrameworkCore.Query;
using System.Linq.Expressions;
using System.Reflection;

namespace Conflux.TestCommon;

internal sealed class TestAsyncQueryProvider<T>(IQueryProvider inner) : IAsyncQueryProvider {
    private static readonly MethodInfo ExecuteTaskMethod = typeof(TestAsyncQueryProvider<T>)
        .GetMethod(nameof(ExecuteTask), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public IQueryable CreateQuery(Expression expression) {
        return new TestAsyncEnumerable<T>(expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) {
        return new TestAsyncEnumerable<TElement>(expression);
    }

    public object? Execute(Expression expression) {
        return inner.Execute(expression);
    }

    public TResult Execute<TResult>(Expression expression) {
        return inner.Execute<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default) {
        var resultType = typeof(TResult);
        var unwrappedType = resultType.IsGenericType && resultType.GetGenericTypeDefinition() == typeof(Task<>)
            ? resultType.GetGenericArguments()[0]
            : resultType;

        return (TResult)ExecuteTaskMethod
            .MakeGenericMethod(unwrappedType)
            .Invoke(this, [expression])!;
    }

    private Task<TInner> ExecuteTask<TInner>(Expression expression) {
        var result = inner.Execute(expression);
        return Task.FromResult((TInner)result!);
    }
}

public static class AsyncQueryableExtensions {
    public static IQueryable<T> AsAsyncQueryable<T>(this IEnumerable<T> source) {
        return new TestAsyncEnumerable<T>(source);
    }
}

internal sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T> {
    public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    public TestAsyncEnumerable(Expression expression) : base(expression) { }

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
        new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
}

internal sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T> {
    public T Current => inner.Current;

    public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());

    public ValueTask DisposeAsync() {
        inner.Dispose();
        return ValueTask.CompletedTask;
    }
}