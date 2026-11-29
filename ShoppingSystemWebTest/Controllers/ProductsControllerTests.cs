using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using ShoppingSystemWeb.Controllers;
using ShoppingSystemWeb.Data;
using ShoppingSystemWeb.Models;
using ShoppingSystemWeb.Services;
using ShoppingSystemWebTest.Helpers;

namespace ShoppingSystemWebTest.Controllers
{
    // Pure unit tests: the context and the DbSet are Moq mocks, no database provider is involved.
    [TestFixture]
    public class ProductsControllerTests
    {
        private List<Product> _products = null!;
        private Mock<DbSet<Product>> _setMock = null!;
        private Mock<ShoppingSystemWebContext> _contextMock = null!;
        private ProductsController _controller = null!;

        // The controller applies no OrderBy, so the page order asserted below comes only from
        // this in-memory list. A real database does not guarantee it.
        [SetUp]
        public void SetUp()
        {
            _products = new List<Product>
            {
                CreateProduct(1, "Whole milk", "Dairy"),
                CreateProduct(2, "Cheddar cheese", "Dairy"),
                CreateProduct(3, "Rye bread", "Bakery"),
                CreateProduct(4, "Butter croissant", "Bakery"),
                CreateProduct(5, "Orange juice", "Drinks"),
                CreateProduct(6, "Fruit yoghurt", "Dairy"),
                CreateProduct(7, "Banana bunch", "Fruit"),
                CreateProduct(8, "Greek kefir", "Dairy")
            };

            _setMock = DbSetMockFactory.Create(_products);
            _setMock.Setup(s => s.FindAsync(It.IsAny<object[]>()))
                .Returns((object[] keys) =>
                    new ValueTask<Product?>(_products.SingleOrDefault(p => p.Id == (int)keys[0])));

            var options = new DbContextOptionsBuilder<ShoppingSystemWebContext>().Options;
            _contextMock = new Mock<ShoppingSystemWebContext>(options);
            _contextMock.Setup(c => c.Product).Returns(_setMock.Object);
            _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

            _controller = new ProductsController(_contextMock.Object);
        }

        [TearDown]
        public void TearDown()
        {
            _controller.Dispose();
        }

        // Index

        [Test]
        public async Task Index_NullPageNumber_ReturnsFirstPageOfThreeProducts()
        {
            var model = await GetIndexModelAsync(null, null);

            Assert.That(model, Is.EqualTo(ProductsWithIds(1, 2, 3)));
            Assert.That(model.PageIndex, Is.EqualTo(1));
            Assert.That(model.TotalPages, Is.EqualTo(3));
        }

        [TestCase(1, new[] { 1, 2, 3 }, false, true)]
        [TestCase(2, new[] { 4, 5, 6 }, true, true)]
        [TestCase(3, new[] { 7, 8 }, true, false)]
        public async Task Index_GivenPageNumber_ReturnsThatPageWithNavigationFlags(
            int pageNumber, int[] expectedIds, bool hasPrevious, bool hasNext)
        {
            var model = await GetIndexModelAsync(pageNumber, null);

            Assert.That(model, Is.EqualTo(ProductsWithIds(expectedIds)));
            Assert.That(model.PageIndex, Is.EqualTo(pageNumber));
            Assert.That(model.HasPreviousPage, Is.EqualTo(hasPrevious));
            Assert.That(model.HasNextPage, Is.EqualTo(hasNext));
        }

        [Test]
        public async Task Index_PageNumberAfterLastPage_ReturnsEmptyPage()
        {
            var model = await GetIndexModelAsync(4, null);

            Assert.That(model, Is.Empty);
            Assert.That(model.PageIndex, Is.EqualTo(4));
            Assert.That(model.HasPreviousPage, Is.True);
            Assert.That(model.HasNextPage, Is.False);
        }

        // Current behaviour: pageNumber is not validated. Only the paging metadata is checked,
        // because the handling of a negative Skip depends on the LINQ provider.
        [TestCase(0)]
        [TestCase(-1)]
        public async Task Index_PageNumberBelowOne_IsPassedThroughWithoutClamping(int pageNumber)
        {
            var model = await GetIndexModelAsync(pageNumber, null);

            Assert.That(model.PageIndex, Is.EqualTo(pageNumber));
            Assert.That(model.HasPreviousPage, Is.False);
        }

        [Test]
        public async Task Index_NoProducts_ReturnsEmptyListWithoutNavigation()
        {
            _products.Clear();

            var model = await GetIndexModelAsync(null, null);

            Assert.That(model, Is.Empty);
            Assert.That(model.TotalPages, Is.Zero);
            Assert.That(model.HasPreviousPage, Is.False);
            Assert.That(model.HasNextPage, Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        public async Task Index_NullOrEmptySearchString_DoesNotFilter(string? searchString)
        {
            var model = await GetIndexModelAsync(null, searchString);

            Assert.That(model, Is.EqualTo(ProductsWithIds(1, 2, 3)));
            Assert.That(model.TotalPages, Is.EqualTo(3));
        }

        [Test]
        public async Task Index_SearchMatchesTitle_ReturnsMatchingProduct()
        {
            var model = await GetIndexModelAsync(null, "bread");

            Assert.That(model, Is.EqualTo(ProductsWithIds(3)));
            Assert.That(model.TotalPages, Is.EqualTo(1));
        }

        [Test]
        public async Task Index_SearchMatchesCategory_ReturnsProductsOfThatCategory()
        {
            var model = await GetIndexModelAsync(null, "Bakery");

            Assert.That(model, Is.EqualTo(ProductsWithIds(3, 4)));
            Assert.That(model.TotalPages, Is.EqualTo(1));
        }

        [Test]
        public async Task Index_SearchMatchesTitleOfOneAndCategoryOfAnother_ReturnsBoth()
        {
            var model = await GetIndexModelAsync(null, "Fruit");

            Assert.That(model, Is.EqualTo(ProductsWithIds(6, 7)));
        }

        [TestCase(1, new[] { 1, 2, 6 }, false, true)]
        [TestCase(2, new[] { 8 }, true, false)]
        public async Task Index_SearchWithSeveralPages_PagesTheFilteredProducts(
            int pageNumber, int[] expectedIds, bool hasPrevious, bool hasNext)
        {
            var model = await GetIndexModelAsync(pageNumber, "Dairy");

            Assert.That(model, Is.EqualTo(ProductsWithIds(expectedIds)));
            Assert.That(model.TotalPages, Is.EqualTo(2));
            Assert.That(model.HasPreviousPage, Is.EqualTo(hasPrevious));
            Assert.That(model.HasNextPage, Is.EqualTo(hasNext));
        }

        [TestCase("Electronics")]
        [TestCase("   ")]
        public async Task Index_SearchWithoutMatches_ReturnsEmptyList(string searchString)
        {
            var model = await GetIndexModelAsync(null, searchString);

            Assert.That(model, Is.Empty);
            Assert.That(model.TotalPages, Is.Zero);
            Assert.That(model.HasNextPage, Is.False);
        }

        // Details

        [Test]
        public async Task Details_NullId_ReturnsNotFoundWithoutQuerying()
        {
            var result = await _controller.Details(null);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            _contextMock.VerifyGet(c => c.Product, Times.Never);
        }

        [Test]
        public async Task Details_UnknownId_ReturnsNotFound()
        {
            var result = await _controller.Details(99);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
        }

        [Test]
        public async Task Details_ExistingId_ReturnsViewWithThatProduct()
        {
            var result = await _controller.Details(2);

            AssertDefaultViewWithModel(result, _products[1]);
        }

        // Create

        [Test]
        public void CreateGet_Always_ReturnsDefaultViewWithoutModel()
        {
            var result = _controller.Create();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.Null);
            _contextMock.VerifyGet(c => c.Product, Times.Never);
        }

        [Test]
        public async Task CreatePost_ValidModel_AddsThenSavesAndRedirectsToIndex()
        {
            var product = CreateProduct(9, "Apple cider", "Drinks");
            var calls = new List<string>();
            _contextMock.Setup(c => c.Add(product)).Callback(() => calls.Add("Add"));
            _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("Save"))
                .ReturnsAsync(1);

            var result = await _controller.Create(product);

            RedirectAssert.ToIndex(result);
            _contextMock.Verify(c => c.Add(product), Times.Once);
            VerifySaved(Times.Once());
            Assert.That(calls, Is.EqualTo(new[] { "Add", "Save" }));
        }

        [Test]
        public async Task CreatePost_InvalidModelState_ReturnsViewWithoutAddingOrSaving()
        {
            var product = CreateProduct(9, "Tea", "Drinks");
            _controller.ModelState.AddModelError(nameof(Product.Title), "Title is too short.");

            var result = await _controller.Create(product);

            AssertDefaultViewWithModel(result, product);
            _contextMock.Verify(c => c.Add(It.IsAny<Product>()), Times.Never);
            VerifySaved(Times.Never());
        }

        [Test]
        public void CreatePost_SaveFails_PropagatesException()
        {
            var product = CreateProduct(9, "Apple cider", "Drinks");
            var failure = new DbUpdateException("Insert failed.");
            SetupSaveToThrow(failure);

            var thrown = Assert.ThrowsAsync<DbUpdateException>(() => _controller.Create(product));

            Assert.That(thrown, Is.SameAs(failure));
        }

        // Edit (GET)

        [Test]
        public async Task EditGet_NullId_ReturnsNotFoundWithoutSearching()
        {
            var result = await _controller.Edit(null);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            _setMock.Verify(s => s.FindAsync(It.IsAny<object[]>()), Times.Never);
        }

        [Test]
        public async Task EditGet_UnknownId_ReturnsNotFound()
        {
            var result = await _controller.Edit(99);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            VerifySearchedOnceFor(99);
        }

        [Test]
        public async Task EditGet_ExistingId_ReturnsViewWithFoundProduct()
        {
            var result = await _controller.Edit(3);

            AssertDefaultViewWithModel(result, _products[2]);
            VerifySearchedOnceFor(3);
        }

        // Edit (POST)

        [TestCase(true)]
        [TestCase(false)]
        public async Task EditPost_IdDiffersFromProductId_ReturnsNotFoundWithoutUpdating(bool isModelValid)
        {
            var product = CreateProduct(2, "Aged cheddar", "Dairy");
            if (!isModelValid)
            {
                _controller.ModelState.AddModelError(nameof(Product.Title), "Invalid title.");
            }

            var result = await _controller.Edit(1, product);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            _contextMock.Verify(c => c.Update(It.IsAny<Product>()), Times.Never);
            VerifySaved(Times.Never());
        }

        [Test]
        public async Task EditPost_ValidModel_UpdatesThenSavesAndRedirectsToIndex()
        {
            var product = CreateProduct(2, "Aged cheddar", "Dairy");
            var calls = new List<string>();
            _contextMock.Setup(c => c.Update(product)).Callback(() => calls.Add("Update"));
            _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("Save"))
                .ReturnsAsync(1);

            var result = await _controller.Edit(2, product);

            RedirectAssert.ToIndex(result);
            _contextMock.Verify(c => c.Update(product), Times.Once);
            VerifySaved(Times.Once());
            Assert.That(calls, Is.EqualTo(new[] { "Update", "Save" }));
        }

        [Test]
        public async Task EditPost_InvalidModelState_ReturnsViewWithoutUpdatingOrSaving()
        {
            var product = CreateProduct(2, "Ham", "Meat");
            _controller.ModelState.AddModelError(nameof(Product.Title), "Title is too short.");

            var result = await _controller.Edit(2, product);

            AssertDefaultViewWithModel(result, product);
            _contextMock.Verify(c => c.Update(It.IsAny<Product>()), Times.Never);
            VerifySaved(Times.Never());
        }

        [Test]
        public async Task EditPost_ConcurrencyConflictAndProductMissing_ReturnsNotFound()
        {
            var product = CreateProduct(99, "Deleted item", "Dairy");
            SetupSaveToThrow(new DbUpdateConcurrencyException("Concurrency conflict."));

            var result = await _controller.Edit(99, product);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            _contextMock.Verify(c => c.Update(product), Times.Once);
            VerifySaved(Times.Once());
        }

        [Test]
        public void EditPost_ConcurrencyConflictAndProductExists_RethrowsSameException()
        {
            var product = CreateProduct(2, "Aged cheddar", "Dairy");
            var conflict = new DbUpdateConcurrencyException("Concurrency conflict.");
            SetupSaveToThrow(conflict);

            var thrown = Assert.ThrowsAsync<DbUpdateConcurrencyException>(
                () => _controller.Edit(2, product));

            Assert.That(thrown, Is.SameAs(conflict));
            _contextMock.Verify(c => c.Update(product), Times.Once);
            VerifySaved(Times.Once());
        }

        [Test]
        public void EditPost_NonConcurrencySaveFailure_PropagatesException()
        {
            var product = CreateProduct(99, "Deleted item", "Dairy");
            var failure = new DbUpdateException("Update failed.");
            SetupSaveToThrow(failure);

            var thrown = Assert.ThrowsAsync<DbUpdateException>(() => _controller.Edit(99, product));

            Assert.That(thrown, Is.SameAs(failure));
        }

        // Delete (GET)

        [Test]
        public async Task DeleteGet_NullId_ReturnsNotFoundWithoutQuerying()
        {
            var result = await _controller.Delete(null);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
            _contextMock.VerifyGet(c => c.Product, Times.Never);
        }

        [Test]
        public async Task DeleteGet_UnknownId_ReturnsNotFound()
        {
            var result = await _controller.Delete(99);

            Assert.That(result, Is.InstanceOf<NotFoundResult>());
        }

        [Test]
        public async Task DeleteGet_ExistingId_ReturnsViewWithProductAndDeletesNothing()
        {
            var result = await _controller.Delete(4);

            AssertDefaultViewWithModel(result, _products[3]);
            _setMock.Verify(s => s.Remove(It.IsAny<Product>()), Times.Never);
            VerifySaved(Times.Never());
        }

        // DeleteConfirmed

        [Test]
        public async Task DeleteConfirmed_ExistingId_RemovesThenSavesAndRedirectsToIndex()
        {
            var product = _products[4];
            var calls = new List<string>();
            _setMock.Setup(s => s.Remove(product)).Callback(() => calls.Add("Remove"));
            _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("Save"))
                .ReturnsAsync(1);

            var result = await _controller.DeleteConfirmed(product.Id);

            RedirectAssert.ToIndex(result);
            VerifySearchedOnceFor(product.Id);
            _setMock.Verify(s => s.Remove(product), Times.Once);
            _setMock.Verify(s => s.Remove(It.IsAny<Product>()), Times.Once);
            VerifySaved(Times.Once());
            Assert.That(calls, Is.EqualTo(new[] { "Remove", "Save" }));
        }

        // Current behaviour (defect): there is no null check, so a missing product reaches Remove.
        // A real DbSet rejects null, and the action throws instead of returning NotFound.
        // The mock is told to behave the same way.
        [Test]
        public void DeleteConfirmed_UnknownIdAndRemoveRejectsNull_ThrowsWithoutSaving()
        {
            _setMock.Setup(s => s.Remove(null!)).Throws(new ArgumentNullException("entity"));

            Assert.ThrowsAsync<ArgumentNullException>(() => _controller.DeleteConfirmed(99));

            VerifySearchedOnceFor(99);
            _setMock.Verify(s => s.Remove(null!), Times.Once);
            VerifySaved(Times.Never());
        }

        [Test]
        public void DeleteConfirmed_SaveFails_PropagatesException()
        {
            var failure = new DbUpdateException("Delete failed.");
            SetupSaveToThrow(failure);

            var thrown = Assert.ThrowsAsync<DbUpdateException>(() => _controller.DeleteConfirmed(1));

            Assert.That(thrown, Is.SameAs(failure));
        }

        // Attributes

        [TestCase(nameof(ProductsController.Create), new[] { typeof(Product) })]
        [TestCase(nameof(ProductsController.Edit), new[] { typeof(int), typeof(Product) })]
        [TestCase(nameof(ProductsController.DeleteConfirmed), new[] { typeof(int) })]
        public void PostAction_Declaration_RequiresHttpPostAndAntiForgeryToken(
            string methodName, Type[] parameterTypes)
        {
            var method = GetAction(methodName, parameterTypes);

            Assert.That(method.GetCustomAttribute<HttpPostAttribute>(), Is.Not.Null);
            Assert.That(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>(), Is.Not.Null);
        }

        [Test]
        public void DeleteConfirmed_Declaration_IsExposedAsDeleteAction()
        {
            var method = GetAction(nameof(ProductsController.DeleteConfirmed), new[] { typeof(int) });

            var actionName = method.GetCustomAttribute<ActionNameAttribute>();

            Assert.That(actionName, Is.Not.Null);
            Assert.That(actionName!.Name, Is.EqualTo("Delete"));
        }

        [TestCase(nameof(ProductsController.Create), new[] { typeof(Product) })]
        [TestCase(nameof(ProductsController.Edit), new[] { typeof(int), typeof(Product) })]
        public void PostAction_ProductParameter_BindsOnlyListedProperties(
            string methodName, Type[] parameterTypes)
        {
            var parameter = GetAction(methodName, parameterTypes)
                .GetParameters()
                .Single(p => p.ParameterType == typeof(Product));

            var bind = parameter.GetCustomAttribute<BindAttribute>();

            Assert.That(bind, Is.Not.Null);
            Assert.That(bind!.Include,
                Is.EquivalentTo(new[] { "Id", "Title", "ExpiredDate", "Category", "Price" }));
        }

        private static Product CreateProduct(int id, string title, string category) => new()
        {
            Id = id,
            Title = title,
            Category = category,
            ExpiredDate = new DateTime(2030, 1, 1),
            Price = 10m
        };

        private static MethodInfo GetAction(string methodName, Type[] parameterTypes) =>
            typeof(ProductsController).GetMethod(methodName, parameterTypes)!;

        private Product[] ProductsWithIds(params int[] ids) =>
            ids.Select(id => _products.Single(p => p.Id == id)).ToArray();

        private async Task<PaginatedList<Product>> GetIndexModelAsync(int? pageNumber, string? searchString)
        {
            var result = await _controller.Index(pageNumber, searchString);

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.InstanceOf<PaginatedList<Product>>());
            return (PaginatedList<Product>)view.Model!;
        }

        private static void AssertDefaultViewWithModel(IActionResult result, Product expected)
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.SameAs(expected));
        }

        private void SetupSaveToThrow(Exception exception) =>
            _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception);

        private void VerifySaved(Times times) =>
            _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), times);

        private void VerifySearchedOnceFor(int id) =>
            _setMock.Verify(
                s => s.FindAsync(It.Is<object[]>(keys => keys.Length == 1 && id.Equals(keys[0]))),
                Times.Once);
    }
}
