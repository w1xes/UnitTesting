using Microsoft.EntityFrameworkCore;
using Moq;

namespace ShoppingSystemWebTest.Helpers
{
    internal static class DbSetMockFactory
    {
        // Builds a Moq DbSet<T> whose synchronous and asynchronous LINQ queries read from "data".
        // FindAsync, Remove etc. are left for each test to set up and verify.
        public static Mock<DbSet<T>> Create<T>(List<T> data) where T : class
        {
            var set = new Mock<DbSet<T>>();

            set.As<IAsyncEnumerable<T>>()
                .Setup(s => s.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
                .Returns(() => new TestAsyncEnumerator<T>(data.GetEnumerator()));

            var queryable = set.As<IQueryable<T>>();
            queryable.Setup(q => q.Provider)
                .Returns(() => new TestAsyncQueryProvider<T>(data.AsQueryable().Provider));
            queryable.Setup(q => q.Expression).Returns(() => data.AsQueryable().Expression);
            queryable.Setup(q => q.ElementType).Returns(typeof(T));
            queryable.Setup(q => q.GetEnumerator()).Returns(() => data.GetEnumerator());

            return set;
        }
    }
}
