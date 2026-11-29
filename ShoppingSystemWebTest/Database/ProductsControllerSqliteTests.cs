using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShoppingSystemWeb.Controllers;
using ShoppingSystemWeb.Data;
using ShoppingSystemWeb.Models;
using ShoppingSystemWeb.Services;
using ShoppingSystemWebTest.Helpers;

namespace ShoppingSystemWebTest.Database
{
    // Drives ProductsController over a real database and covers what mocks cannot show:
    // stored data, query translation and provider errors. Input guards are unit tested in
    // Controllers/ProductsControllerTests. Each test gives the controller a new context,
    // as a web request would, and checks the outcome through yet another one.
    [TestFixture]
    public class ProductsControllerSqliteTests : SqliteDatabaseTestBase
    {
        private ShoppingSystemWebContext _context = null!;
        private ProductsController _controller = null!;

        // NUnit runs this after the base class SetUp, so the schema already exists.
        [SetUp]
        public void CreateController()
        {
            _context = CreateContext();
            _controller = new ProductsController(_context);
        }

        [TearDown]
        public void DisposeController()
        {
            _controller.Dispose();
            _context.Dispose();
        }

        [Test]
        public async Task Create_ValidProduct_InsertsRowAndRedirectsToIndex()
        {
            var product = NewProduct("Cheddar cheese", "Milk food", 40.50m);

            var result = await _controller.Create(product);

            RedirectAssert.ToIndex(result);
            var stored = Load(product.Id);
            Assert.That(stored, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(stored!.Title, Is.EqualTo("Cheddar cheese"));
                Assert.That(stored.Category, Is.EqualTo("Milk food"));
                Assert.That(stored.Price, Is.EqualTo(40.50m));
                Assert.That(stored.ExpiredDate, Is.EqualTo(new DateTime(2022, 7, 1)));
            });
        }

        [Test]
        public async Task Create_UnusedClientSuppliedId_SqliteStoresThatId()
        {
            // Current behaviour (defect): Id is part of the Bind list and the action does not
            // reset it. SQLite stores the id; SQL Server's identity column is expected to
            // reject it with DbUpdateException (not tested).
            var product = NewProduct();
            product.Id = 500;

            var result = await _controller.Create(product);

            RedirectAssert.ToIndex(result);
            Assert.That(Load(500), Is.Not.Null);
        }

        [Test]
        public void Create_ExistingId_ThrowsDbUpdateException()
        {
            var existing = NewProduct("Oat cakes");
            Insert(existing);
            var duplicate = NewProduct("Butter");
            duplicate.Id = existing.Id;

            // Current behaviour (defect): the action does not handle a duplicate key.
            Assert.That(() => _controller.Create(duplicate), Throws.TypeOf<DbUpdateException>());
            Assert.That(Load(existing.Id)!.Title, Is.EqualTo("Oat cakes"));
        }

        [Test]
        public async Task Details_ExistingId_ReturnsViewWithStoredProduct()
        {
            var butter = NewProduct("Butter", "Milk food", 30.80m);
            Insert(NewProduct("Oat cakes"), butter);

            var result = await _controller.Details(butter.Id);

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var model = (Product)((ViewResult)result).Model!;
            Assert.Multiple(() =>
            {
                Assert.That(model.Id, Is.EqualTo(butter.Id));
                Assert.That(model.Title, Is.EqualTo("Butter"));
                Assert.That(model.Price, Is.EqualTo(30.80m));
            });
        }

        [Test]
        public async Task Details_MissingId_ReturnsNotFound()
        {
            Insert(NewProduct());

            var result = await _controller.Details(999);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
        }

        [Test]
        public async Task EditPost_ValidProduct_UpdatesRowAndRedirectsToIndex()
        {
            var original = NewProduct();
            Insert(original);
            var edited = NewProduct("Rye crackers", "Bakery", 55.15m);
            edited.Id = original.Id;
            edited.ExpiredDate = new DateTime(2023, 1, 15);

            var result = await _controller.Edit(original.Id, edited);

            RedirectAssert.ToIndex(result);
            var stored = Load(original.Id)!;
            Assert.Multiple(() =>
            {
                Assert.That(stored.Title, Is.EqualTo("Rye crackers"));
                Assert.That(stored.Category, Is.EqualTo("Bakery"));
                Assert.That(stored.Price, Is.EqualTo(55.15m));
                Assert.That(stored.ExpiredDate, Is.EqualTo(new DateTime(2023, 1, 15)));
            });
            Assert.That(CountRows(), Is.EqualTo(1));
        }

        [Test]
        public async Task EditPost_RowNoLongerExists_ReturnsNotFound()
        {
            var edited = NewProduct();
            edited.Id = 999;

            // The database reports no affected rows, which takes the concurrency branch.
            var result = await _controller.Edit(999, edited);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            Assert.That(CountRows(), Is.Zero);
        }

        [Test]
        public async Task EditPost_ZeroId_InsertsNewRow()
        {
            var original = NewProduct("Oat cakes");
            Insert(original);
            var withoutId = NewProduct("Butter");

            var result = await _controller.Edit(0, withoutId);

            // Current behaviour (defect): Update treats an unset key as a new entity,
            // so editing id 0 creates a product instead of returning NotFound.
            RedirectAssert.ToIndex(result);
            Assert.That(CountRows(), Is.EqualTo(2));
            Assert.That(Load(withoutId.Id)!.Title, Is.EqualTo("Butter"));
            Assert.That(Load(original.Id)!.Title, Is.EqualTo("Oat cakes"));
        }

        [Test]
        public async Task DeleteConfirmed_ExistingId_DeletesOnlyThatRowAndRedirectsToIndex()
        {
            var oatCakes = NewProduct("Oat cakes");
            var butter = NewProduct("Butter");
            Insert(oatCakes, butter);

            var result = await _controller.DeleteConfirmed(oatCakes.Id);

            RedirectAssert.ToIndex(result);
            Assert.That(Load(oatCakes.Id), Is.Null);
            Assert.That(Load(butter.Id), Is.Not.Null);
        }

        [Test]
        public void DeleteConfirmed_MissingId_ThrowsArgumentNullException()
        {
            Insert(NewProduct());

            // Current behaviour (defect): the null result of FindAsync is passed to Remove
            // instead of returning NotFound.
            Assert.That(() => _controller.DeleteConfirmed(999), Throws.TypeOf<ArgumentNullException>());
            Assert.That(CountRows(), Is.EqualTo(1));
        }

        [Test]
        public async Task Index_EveryPage_ReturnsEachProductExactlyOnce()
        {
            // The query has no OrderBy, so only the combined content is asserted, not the order.
            var products = InsertNumberedProducts(7);
            var returnedIds = new List<int>();

            for (var pageNumber = 1; pageNumber <= 3; pageNumber++)
            {
                var page = await GetIndexPageAsync(pageNumber);
                returnedIds.AddRange(page.Select(p => p.Id));
            }

            Assert.That(returnedIds, Is.EquivalentTo(products.Select(p => p.Id)));
        }

        [Test]
        public async Task Index_PageNumberZero_SqliteReturnsRowsWithPageIndexZero()
        {
            InsertNumberedProducts(4);

            var page = await GetIndexPageAsync(pageNumber: 0);

            // Current behaviour (defect): the page number is not validated. SQLite treats the
            // resulting negative offset as zero; SQL Server, which the application uses,
            // is expected to behave differently (not tested).
            Assert.That(page, Has.Count.EqualTo(3));
            Assert.That(page.PageIndex, Is.Zero);
            Assert.That(page.HasNextPage, Is.True);
        }

        [Test]
        public async Task Index_SearchStringInTitleOrCategory_ReturnsBothKindsOfMatch()
        {
            InsertSearchProducts();

            var page = await GetIndexPageAsync(searchString: "Milk");

            // "Milk chocolate" matches by title, the other two by category.
            Assert.That(page.Select(p => p.Title),
                Is.EquivalentTo(new[] { "Milk chocolate", "Butter", "Cheese" }));
        }

        [Test]
        public async Task Index_SearchStringInDifferentCase_SqliteReturnsNoMatches()
        {
            // Provider-specific: SQLite translates Contains to a case-sensitive search.
            InsertSearchProducts();

            var sameCase = await GetIndexPageAsync(searchString: "Butter");
            var otherCase = await GetIndexPageAsync(searchString: "butter");

            Assert.That(sameCase.Select(p => p.Title), Is.EqualTo(new[] { "Butter" }));
            Assert.That(otherCase, Is.Empty);
        }

        [Test]
        public async Task Index_SearchWithSecondPage_PagesOnlyTheMatches()
        {
            var matches = InsertNumberedProducts(5);
            Insert(NewProduct("Butter", "Milk food"), NewProduct("Cheese", "Milk food"));

            var firstPage = await GetIndexPageAsync(pageNumber: 1, searchString: "Product");
            var secondPage = await GetIndexPageAsync(pageNumber: 2, searchString: "Product");

            Assert.That(firstPage, Has.Count.EqualTo(3));
            Assert.That(secondPage, Has.Count.EqualTo(2));
            Assert.That(secondPage.TotalPages, Is.EqualTo(2));
            Assert.That(firstPage.Concat(secondPage).Select(p => p.Id),
                Is.EquivalentTo(matches.Select(p => p.Id)));
        }

        [Test]
        public async Task Index_StoredProducts_AreNotTracked()
        {
            InsertNumberedProducts(3);

            await _controller.Index(null, null);

            Assert.That(_context.ChangeTracker.Entries(), Is.Empty);
        }

        private async Task<PaginatedList<Product>> GetIndexPageAsync(
            int? pageNumber = null,
            string? searchString = null)
        {
            var result = await _controller.Index(pageNumber, searchString);

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var model = ((ViewResult)result).Model;
            Assert.That(model, Is.InstanceOf<PaginatedList<Product>>());
            return (PaginatedList<Product>)model!;
        }

        private Product[] InsertNumberedProducts(int count)
        {
            var products = Enumerable.Range(1, count)
                .Select(number => NewProduct($"Product {number}"))
                .ToArray();
            Insert(products);
            return products;
        }

        private void InsertSearchProducts()
        {
            Insert(
                NewProduct("Oat cakes", "Grocery"),
                NewProduct("Milk chocolate", "Sweets"),
                NewProduct("Butter", "Milk food"),
                NewProduct("Cheese", "Milk food"));
        }
    }
}
