using Microsoft.EntityFrameworkCore;
using ShoppingSystemWeb.Data;
using ShoppingSystemWeb.Models;

namespace ShoppingSystemWebTest.Database
{
    // Common data access for database tests. A derived class picks the provider by
    // assigning Options in its SetUp method.
    public abstract class DatabaseTestBase
    {
        protected DbContextOptions<ShoppingSystemWebContext> Options { get; set; } = null!;

        protected ShoppingSystemWebContext CreateContext() => new ShoppingSystemWebContext(Options);

        protected static Product NewProduct(
            string title = "Oat cakes",
            string category = "Grocery",
            decimal price = 48.60m)
        {
            return new Product
            {
                Title = title,
                Category = category,
                Price = price,
                ExpiredDate = new DateTime(2022, 7, 1)
            };
        }

        protected void Insert(params Product[] products)
        {
            using var context = CreateContext();
            context.Product.AddRange(products);
            context.SaveChanges();
        }

        // Reads through a new context, so the result can only come from the database.
        protected Product? Load(int id)
        {
            using var context = CreateContext();
            return context.Product.SingleOrDefault(p => p.Id == id);
        }

        protected int CountRows()
        {
            using var context = CreateContext();
            return context.Product.Count();
        }
    }
}
