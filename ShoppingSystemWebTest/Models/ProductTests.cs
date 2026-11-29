using System.ComponentModel.DataAnnotations;
using ShoppingSystemWeb.Models;

namespace ShoppingSystemWebTest.Models
{
    [TestFixture]
    public class ProductTests
    {
        [Test]
        public void Validate_ValidProduct_HasNoErrors()
        {
            var product = CreateValidProduct();

            var results = Validate(product);

            Assert.That(results, Is.Empty);
        }

        [Test]
        public void Validate_NewProduct_ReportsTitleCategoryAndPrice()
        {
            var product = new Product();

            var results = Validate(product);

            Assert.That(
                results.SelectMany(r => r.MemberNames),
                Is.EquivalentTo(new[] { nameof(Product.Title), nameof(Product.Category), nameof(Product.Price) }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("     ")]
        public void Validate_MissingTitle_ReportsSingleTitleError(string? title)
        {
            var product = CreateValidProduct();
            product.Title = title;

            var results = Validate(product);

            AssertSingleError(results, nameof(Product.Title));
        }

        [TestCase(5)]
        [TestCase(6)]
        [TestCase(99)]
        [TestCase(100)]
        public void Validate_TitleLengthWithinLimits_HasNoErrors(int length)
        {
            var product = CreateValidProduct();
            product.Title = new string('a', length);

            var results = Validate(product);

            Assert.That(results, Is.Empty);
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(101)]
        public void Validate_TitleLengthOutsideLimits_ReportsTitleError(int length)
        {
            var product = CreateValidProduct();
            product.Title = new string('a', length);

            var results = Validate(product);

            AssertSingleError(results, nameof(Product.Title));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Validate_MissingCategory_ReportsSingleCategoryError(string? category)
        {
            var product = CreateValidProduct();
            product.Category = category;

            var results = Validate(product);

            AssertSingleError(results, nameof(Product.Category));
        }

        [TestCase(1)]
        [TestCase(49)]
        [TestCase(50)]
        public void Validate_CategoryLengthWithinLimit_HasNoErrors(int length)
        {
            var product = CreateValidProduct();
            product.Category = new string('a', length);

            var results = Validate(product);

            Assert.That(results, Is.Empty);
        }

        [Test]
        public void Validate_CategoryLongerThanFifty_ReportsCategoryError()
        {
            var product = CreateValidProduct();
            product.Category = new string('a', 51);

            var results = Validate(product);

            AssertSingleError(results, nameof(Product.Category));
        }

        [TestCase(1)]
        [TestCase(1.01)]
        [TestCase(999.99)]
        [TestCase(1000)]
        public void Validate_PriceWithinRange_HasNoErrors(decimal price)
        {
            var product = CreateValidProduct();
            product.Price = price;

            var results = Validate(product);

            Assert.That(results, Is.Empty);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(0.49)]
        [TestCase(0.5)]
        [TestCase(1000.51)]
        [TestCase(1001)]
        public void Validate_PriceOutsideRange_ReportsPriceError(decimal price)
        {
            var product = CreateValidProduct();
            product.Price = price;

            var results = Validate(product);

            AssertSingleError(results, nameof(Product.Price));
        }

        // Pins a defect: [Range(1, 1000)] uses the int overload, which rounds the decimal price
        // to an integer (midpoints go to the even number) before comparing it with the limits.
        [TestCase(0.51)]
        [TestCase(0.99)]
        [TestCase(1000.01)]
        [TestCase(1000.5)]
        public void Validate_PriceOutsideRangeButRoundingIntoIt_HasNoErrors(decimal price)
        {
            var product = CreateValidProduct();
            product.Price = price;

            var results = Validate(product);

            Assert.That(results, Is.Empty);
        }

        private static Product CreateValidProduct() => new Product
        {
            Title = "Oat cakes",
            Category = "Grocery",
            ExpiredDate = new DateTime(2030, 1, 1),
            Price = 48.60M
        };

        private static List<ValidationResult> Validate(Product product)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(product, new ValidationContext(product), results, validateAllProperties: true);
            return results;
        }

        // Messages are localizable, so only the failing member is checked.
        private static void AssertSingleError(List<ValidationResult> results, string memberName)
        {
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].MemberNames, Is.EqualTo(new[] { memberName }));
        }
    }
}
