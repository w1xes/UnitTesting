using Microsoft.EntityFrameworkCore;
using ShoppingSystemWeb.Data;

namespace ShoppingSystemWebTest.Database
{
    // The basic CRUD cycle on the EF Core InMemory provider, for comparison with SQLite.
    // InMemory is not a relational database: it runs no SQL and has no relational schema.
    [TestFixture]
    public class ProductCrudInMemoryTests : DatabaseTestBase
    {
        [SetUp]
        public void CreateDatabase()
        {
            // A unique name keeps the data of one test invisible to the others.
            Options = new DbContextOptionsBuilder<ShoppingSystemWebContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
        }

        [TearDown]
        public void DeleteDatabase()
        {
            using var context = CreateContext();
            context.Database.EnsureDeleted();
        }

        [Test]
        public async Task SaveChangesAsync_NewProduct_AssignsIdAndPersists()
        {
            var product = NewProduct();
            using var context = CreateContext();
            context.Product.Add(product);

            await context.SaveChangesAsync();

            Assert.That(product.Id, Is.GreaterThan(0));
            var stored = Load(product.Id);
            Assert.That(stored, Is.Not.Null.And.Not.SameAs(product));
            Assert.Multiple(() =>
            {
                Assert.That(stored!.Title, Is.EqualTo("Oat cakes"));
                Assert.That(stored.Category, Is.EqualTo("Grocery"));
                Assert.That(stored.Price, Is.EqualTo(48.60m));
                Assert.That(stored.ExpiredDate, Is.EqualTo(new DateTime(2022, 7, 1)));
            });
        }

        [Test]
        public async Task FindAsync_MissingId_ReturnsNull()
        {
            Insert(NewProduct());
            using var context = CreateContext();

            var found = await context.Product.FindAsync(999);

            Assert.That(found, Is.Null);
        }

        [Test]
        public async Task Update_DetachedProduct_PersistsNewValues()
        {
            var product = NewProduct();
            Insert(product);
            var detached = NewProduct("Rye crackers");
            detached.Id = product.Id;
            using var context = CreateContext();
            context.Product.Update(detached);

            await context.SaveChangesAsync();

            Assert.That(Load(product.Id)!.Title, Is.EqualTo("Rye crackers"));
            Assert.That(CountRows(), Is.EqualTo(1));
        }

        [Test]
        public async Task Remove_ExistingProduct_DeletesIt()
        {
            var product = NewProduct();
            Insert(product);
            using var context = CreateContext();
            context.Product.Remove(await context.Product.SingleAsync(p => p.Id == product.Id));

            await context.SaveChangesAsync();

            Assert.That(Load(product.Id), Is.Null);
        }
    }
}
