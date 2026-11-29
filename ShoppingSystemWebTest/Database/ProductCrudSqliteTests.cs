using Microsoft.EntityFrameworkCore;

namespace ShoppingSystemWebTest.Database
{
    // CRUD operations of the application's context on a relational database.
    [TestFixture]
    public class ProductCrudSqliteTests : SqliteDatabaseTestBase
    {
        [Test]
        public async Task SaveChangesAsync_NewProduct_AssignsIdAndPersistsAllProperties()
        {
            var product = NewProduct("Cheddar cheese", "Milk food", 40.50m);
            using var context = CreateContext();
            context.Product.Add(product);

            var written = await context.SaveChangesAsync();

            Assert.That(written, Is.EqualTo(1));
            Assert.That(product.Id, Is.GreaterThan(0));
            var stored = Load(product.Id);
            Assert.That(stored, Is.Not.Null.And.Not.SameAs(product));
            Assert.Multiple(() =>
            {
                Assert.That(stored!.Title, Is.EqualTo("Cheddar cheese"));
                Assert.That(stored.Category, Is.EqualTo("Milk food"));
                Assert.That(stored.Price, Is.EqualTo(40.50m));
                Assert.That(stored.ExpiredDate, Is.EqualTo(new DateTime(2022, 7, 1)));
            });
        }

        [Test]
        public void SaveChangesAsync_MissingRequiredTitle_ThrowsDbUpdateException()
        {
            var product = NewProduct();
            product.Title = null;
            using var context = CreateContext();
            context.Product.Add(product);

            // [Required] on the model makes the column NOT NULL in the schema built by EnsureCreated.
            Assert.That(() => context.SaveChangesAsync(), Throws.TypeOf<DbUpdateException>());
            Assert.That(CountRows(), Is.Zero);
        }

        [Test]
        public async Task FindAsync_ExistingId_ReturnsStoredProduct()
        {
            var butter = NewProduct("Butter", "Milk food", 30.80m);
            Insert(NewProduct("Oat cakes"), butter);
            using var context = CreateContext();

            var found = await context.Product.FindAsync(butter.Id);

            Assert.That(found, Is.Not.Null.And.Not.SameAs(butter));
            Assert.That(found!.Title, Is.EqualTo("Butter"));
            Assert.That(found.Price, Is.EqualTo(30.80m));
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
        public async Task SaveChangesAsync_TrackedProductModified_PersistsNewValues()
        {
            var product = NewProduct();
            Insert(product);
            using var context = CreateContext();
            var tracked = await context.Product.SingleAsync(p => p.Id == product.Id);
            tracked.Title = "Rye crackers";
            tracked.Category = "Bakery";
            tracked.Price = 55.15m;
            tracked.ExpiredDate = new DateTime(2023, 1, 15);

            var written = await context.SaveChangesAsync();

            Assert.That(written, Is.EqualTo(1));
            var stored = Load(product.Id)!;
            Assert.Multiple(() =>
            {
                Assert.That(stored.Title, Is.EqualTo("Rye crackers"));
                Assert.That(stored.Category, Is.EqualTo("Bakery"));
                Assert.That(stored.Price, Is.EqualTo(55.15m));
                Assert.That(stored.ExpiredDate, Is.EqualTo(new DateTime(2023, 1, 15)));
            });
        }

        [Test]
        public async Task Update_DetachedProduct_PersistsNewValues()
        {
            var product = NewProduct();
            Insert(product);
            var detached = NewProduct("Rye crackers", "Bakery", 55.15m);
            detached.Id = product.Id;
            using var context = CreateContext();
            context.Product.Update(detached);

            await context.SaveChangesAsync();

            var stored = Load(product.Id)!;
            Assert.Multiple(() =>
            {
                Assert.That(stored.Title, Is.EqualTo("Rye crackers"));
                Assert.That(stored.Category, Is.EqualTo("Bakery"));
                Assert.That(stored.Price, Is.EqualTo(55.15m));
            });
            Assert.That(CountRows(), Is.EqualTo(1));
        }

        [Test]
        public async Task Update_StaleDetachedProduct_OverwritesNewerValues()
        {
            var product = NewProduct(category: "Grocery", price: 48.60m);
            Insert(product);
            var stale = Load(product.Id)!;
            using (var otherContext = CreateContext())
            {
                var other = await otherContext.Product.SingleAsync(p => p.Id == product.Id);
                other.Category = "Bakery";
                await otherContext.SaveChangesAsync();
            }

            stale.Price = 50m;
            using var context = CreateContext();
            context.Product.Update(stale);

            await context.SaveChangesAsync();

            // Current behaviour: the model has no concurrency token, so the last write silently wins.
            var stored = Load(product.Id)!;
            Assert.That(stored.Category, Is.EqualTo("Grocery"));
            Assert.That(stored.Price, Is.EqualTo(50m));
        }

        [Test]
        public void Update_MissingId_ThrowsDbUpdateConcurrencyException()
        {
            var missing = NewProduct();
            missing.Id = 999;
            using var context = CreateContext();
            context.Product.Update(missing);

            Assert.That(() => context.SaveChangesAsync(), Throws.TypeOf<DbUpdateConcurrencyException>());
            Assert.That(CountRows(), Is.Zero);
        }

        [Test]
        public async Task Remove_TrackedProduct_DeletesOnlyThatRow()
        {
            var oatCakes = NewProduct("Oat cakes");
            var butter = NewProduct("Butter");
            Insert(oatCakes, butter);
            using var context = CreateContext();
            var tracked = await context.Product.SingleAsync(p => p.Id == oatCakes.Id);
            context.Product.Remove(tracked);

            var written = await context.SaveChangesAsync();

            Assert.That(written, Is.EqualTo(1));
            Assert.That(Load(oatCakes.Id), Is.Null);
            Assert.That(Load(butter.Id), Is.Not.Null);
        }
    }
}
