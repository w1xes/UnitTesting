using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Moq;
using ShoppingSystemWeb.Data;
using ShoppingSystemWeb.Models;

namespace ShoppingSystemWebTest.Models
{
    // SeedData constructs the context itself, so only the service provider can be mocked,
    // and the EF Core InMemory provider stands in for the database.
    // It also parses its dates with the current culture, so the invariant culture is set
    // here; unlike a named culture, it exists even in globalization-invariant mode.
    [TestFixture]
    [SetCulture("")]
    public class SeedDataTests
    {
        private DbContextOptions<ShoppingSystemWebContext> _options = null!;
        private Mock<IServiceProvider> _serviceProviderMock = null!;

        [SetUp]
        public void SetUp()
        {
            _options = new DbContextOptionsBuilder<ShoppingSystemWebContext>()
                .UseInMemoryDatabase($"SeedData-{Guid.NewGuid()}")
                .Options;

            // GetRequiredService<T>() is an extension method that calls GetService(typeof(T)).
            _serviceProviderMock = new Mock<IServiceProvider>();
            _serviceProviderMock
                .Setup(p => p.GetService(typeof(DbContextOptions<ShoppingSystemWebContext>)))
                .Returns(_options);
        }

        [TearDown]
        public void TearDown()
        {
            using var context = CreateContext();
            context.Database.EnsureDeleted();
        }

        [Test]
        public void Initialize_EmptyDatabase_AddsFourProducts()
        {
            SeedData.Initialize(_serviceProviderMock.Object);

            using var context = CreateContext();
            Assert.That(context.Product.Count(), Is.EqualTo(4));
            Assert.That(context.Product.Select(p => p.Id).ToList(), Is.Unique.And.All.GreaterThan(0));
        }

        // "Grosary" is a typo in the application's seed data; the current value is asserted.
        [TestCase("Oat cakes", "Grosary", 48.60, 7)]
        [TestCase("Milk", "Milk food", 25.20, 6)]
        [TestCase("Butter", "Milk food", 30.80, 4)]
        [TestCase("Cheese", "Milk food", 40.50, 5)]
        public void Initialize_EmptyDatabase_AddsProductWithExpectedValues(
            string title, string category, decimal price, int expiryMonth)
        {
            SeedData.Initialize(_serviceProviderMock.Object);

            using var context = CreateContext();
            var product = context.Product.Single(p => p.Title == title);
            Assert.That(product.Category, Is.EqualTo(category));
            Assert.That(product.Price, Is.EqualTo(price));
            Assert.That(product.ExpiredDate, Is.EqualTo(new DateTime(2022, expiryMonth, 1)));
        }

        // Pins a defect: "Milk" has 4 characters, but Product.Title requires at least 5.
        [Test]
        public void Initialize_EmptyDatabase_SeedsMilkThatViolatesTitleMinimumLength()
        {
            SeedData.Initialize(_serviceProviderMock.Object);

            using var context = CreateContext();
            var invalidProducts = context.Product.ToList()
                .Where(p => !Validator.TryValidateObject(p, new ValidationContext(p), null, validateAllProperties: true))
                .ToList();

            Assert.That(invalidProducts.Select(p => p.Title), Is.EqualTo(new[] { "Milk" }));

            var results = new List<ValidationResult>();
            var milk = invalidProducts.Single();
            Validator.TryValidateObject(milk, new ValidationContext(milk), results, validateAllProperties: true);
            Assert.That(results.SelectMany(r => r.MemberNames), Is.EqualTo(new[] { nameof(Product.Title) }));
        }

        // Pins a defect: the seed dates depend on the server culture. The Thai Buddhist
        // calendar reads the year 2022 as Buddhist era, which is Gregorian year 1479.
        [Test]
        public void Initialize_ThaiCulture_StoresShiftedExpiryYear()
        {
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
            }
            catch (CultureNotFoundException)
            {
                Assert.Ignore("The th-TH culture is not available on this machine.");
            }

            try
            {
                SeedData.Initialize(_serviceProviderMock.Object);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            using var context = CreateContext();
            Assert.That(
                context.Product.ToList().Select(p => p.ExpiredDate.Year),
                Is.EqualTo(new[] { 1479, 1479, 1479, 1479 }));
        }

        [Test]
        public void Initialize_DatabaseHasData_DoesNotAddProducts()
        {
            using (var arrangeContext = CreateContext())
            {
                arrangeContext.Product.Add(new Product
                {
                    Title = "Existing product",
                    Category = "Other",
                    ExpiredDate = new DateTime(2030, 1, 1),
                    Price = 10M
                });
                arrangeContext.SaveChanges();
            }

            SeedData.Initialize(_serviceProviderMock.Object);

            using var context = CreateContext();
            Assert.That(context.Product.Select(p => p.Title).ToList(), Is.EqualTo(new[] { "Existing product" }));
        }

        [Test]
        public void Initialize_WhenCalled_RequestsContextOptionsFromProviderOnce()
        {
            SeedData.Initialize(_serviceProviderMock.Object);

            _serviceProviderMock.Verify(
                p => p.GetService(typeof(DbContextOptions<ShoppingSystemWebContext>)),
                Times.Once);
            _serviceProviderMock.VerifyNoOtherCalls();
        }

        private ShoppingSystemWebContext CreateContext() => new ShoppingSystemWebContext(_options);
    }
}
