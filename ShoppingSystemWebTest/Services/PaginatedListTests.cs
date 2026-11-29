using ShoppingSystemWeb.Models;
using ShoppingSystemWeb.Services;
using ShoppingSystemWebTest.Helpers;

namespace ShoppingSystemWebTest.Services
{
    [TestFixture]
    public class PaginatedListTests
    {
        [Test]
        public void Constructor_WithItems_StoresItemsInOrderAndPageIndex()
        {
            var items = new List<string> { "first", "second", "third" };

            var page = new PaginatedList<string>(items, count: 10, pageIndex: 2, pageSize: 3);

            Assert.That(page, Is.EqualTo(items));
            Assert.That(page.PageIndex, Is.EqualTo(2));
            Assert.That(page.TotalPages, Is.EqualTo(4));
        }

        [TestCase(0, 3, 0)]
        [TestCase(1, 3, 1)]
        [TestCase(2, 3, 1)]
        [TestCase(3, 3, 1)]
        [TestCase(4, 3, 2)]
        [TestCase(6, 3, 2)]
        [TestCase(7, 3, 3)]
        [TestCase(5, 1, 5)]
        [TestCase(100, 100, 1)]
        [TestCase(101, 100, 2)]
        public void Constructor_CountAndPageSize_RoundsTotalPagesUp(int count, int pageSize, int expectedTotalPages)
        {
            var page = new PaginatedList<string>(new List<string>(), count, pageIndex: 1, pageSize);

            Assert.That(page.TotalPages, Is.EqualTo(expectedTotalPages));
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        public void HasPreviousPage_PageIndex_IsTrueOnlyAfterFirstPage(int pageIndex, bool expected)
        {
            var page = new PaginatedList<string>(new List<string>(), count: 9, pageIndex, pageSize: 3);

            Assert.That(page.HasPreviousPage, Is.EqualTo(expected));
        }

        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        public void HasNextPage_PageIndex_IsTrueOnlyBeforeLastPage(int pageIndex, bool expected)
        {
            var page = new PaginatedList<string>(new List<string>(), count: 9, pageIndex, pageSize: 3);

            Assert.That(page.HasNextPage, Is.EqualTo(expected));
        }

        [Test]
        public void HasPreviousPageAndHasNextPage_NoItems_AreBothFalse()
        {
            var page = new PaginatedList<string>(new List<string>(), count: 0, pageIndex: 1, pageSize: 3);

            Assert.That(page.HasPreviousPage, Is.False);
            Assert.That(page.HasNextPage, Is.False);
        }

        [TestCase(1, new[] { 1, 2, 3 }, false, true)]
        [TestCase(2, new[] { 4, 5, 6 }, true, true)]
        [TestCase(3, new[] { 7 }, true, false)]
        public async Task CreateAsync_PageWithinRange_ReturnsItemsOfThatPage(
            int pageIndex, int[] expectedIds, bool expectedHasPrevious, bool expectedHasNext)
        {
            var set = DbSetMockFactory.Create(CreateProducts(7));

            var page = await PaginatedList<Product>.CreateAsync(set.Object, pageIndex, pageSize: 3);

            Assert.That(page.Select(p => p.Id), Is.EqualTo(expectedIds));
            Assert.That(page.PageIndex, Is.EqualTo(pageIndex));
            Assert.That(page.TotalPages, Is.EqualTo(3));
            Assert.That(page.HasPreviousPage, Is.EqualTo(expectedHasPrevious));
            Assert.That(page.HasNextPage, Is.EqualTo(expectedHasNext));
        }

        [Test]
        public async Task CreateAsync_EmptySource_ReturnsEmptyListWithZeroPages()
        {
            var set = DbSetMockFactory.Create(new List<Product>());

            var page = await PaginatedList<Product>.CreateAsync(set.Object, pageIndex: 1, pageSize: 3);

            Assert.That(page, Is.Empty);
            Assert.That(page.TotalPages, Is.Zero);
            Assert.That(page.HasPreviousPage, Is.False);
            Assert.That(page.HasNextPage, Is.False);
        }

        [Test]
        public async Task CreateAsync_PageBeyondLast_ReturnsEmptyListAndKeepsRequestedIndex()
        {
            var set = DbSetMockFactory.Create(CreateProducts(7));

            var page = await PaginatedList<Product>.CreateAsync(set.Object, pageIndex: 5, pageSize: 3);

            Assert.That(page, Is.Empty);
            Assert.That(page.PageIndex, Is.EqualTo(5));
            Assert.That(page.TotalPages, Is.EqualTo(3));
            Assert.That(page.HasPreviousPage, Is.True);
            Assert.That(page.HasNextPage, Is.False);
        }

        // Current behaviour (defect): pageIndex is not validated. The returned items are not
        // asserted, because the handling of a negative Skip depends on the LINQ provider.
        [TestCase(0)]
        [TestCase(-1)]
        public async Task CreateAsync_PageIndexBelowOne_KeepsInvalidIndex(int pageIndex)
        {
            var set = DbSetMockFactory.Create(CreateProducts(7));

            var page = await PaginatedList<Product>.CreateAsync(set.Object, pageIndex, pageSize: 3);

            Assert.That(page.PageIndex, Is.EqualTo(pageIndex));
            Assert.That(page.HasPreviousPage, Is.False);
        }

        [Test]
        public async Task CreateAsync_FilteredSource_CountsOnlyMatchingItems()
        {
            var set = DbSetMockFactory.Create(CreateProducts(7));
            var source = set.Object.Where(p => p.Id > 3);

            var page = await PaginatedList<Product>.CreateAsync(source, pageIndex: 2, pageSize: 3);

            Assert.That(page.Select(p => p.Id), Is.EqualTo(new[] { 7 }));
            Assert.That(page.TotalPages, Is.EqualTo(2));
        }

        private static List<Product> CreateProducts(int count) =>
            Enumerable.Range(1, count)
                .Select(id => new Product { Id = id })
                .ToList();
    }
}
