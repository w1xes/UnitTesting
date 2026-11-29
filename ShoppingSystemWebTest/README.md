# ShoppingSystemWebTest

Tests for `ShoppingSystemWeb`, written with NUnit and Moq.

## Run

From the repository root:

```powershell
dotnet test ShoppingSystem.sln
```

The projects target `net6.0`. The test project sets `RollForward=Major`, so the tests also run when only a newer ASP.NET Core runtime is installed. No SQL Server or LocalDB is needed.

## 1. What logic is tested

| Unit | Logic | Tests |
|------|-------|-------|
| `ProductsController` | search by title or category, paging, CRUD actions, `NotFound` guards, `ModelState` checks, concurrency conflicts, action attributes | `Controllers/ProductsControllerTests.cs` |
| `HomeController` | returned views, request id on the error page | `Controllers/HomeControllerTests.cs` |
| `GreetingController` | returned view | `Controllers/GreetingControllerTests.cs` |
| `PaginatedList<T>` | page count, previous/next flags, `CreateAsync` | `Services/PaginatedListTests.cs` |
| `Product` | validation attributes and their boundaries | `Models/ProductTests.cs` |
| `SeedData` | seeding only an empty database | `Models/SeedDataTests.cs` |
| `ErrorViewModel` | `ShowRequestId` | `Models/ErrorViewModelTests.cs` |

## 2. Isolation with Moq

| Dependency | Replacement |
|------------|-------------|
| `ShoppingSystemWebContext` | `Mock<ShoppingSystemWebContext>` |
| `DbSet<Product>` | `Mock<DbSet<Product>>` built by `Helpers/DbSetMockFactory.cs`; `Helpers/AsyncQueryHelpers.cs` makes EF Core async queries work over a list |
| `ILogger<HomeController>`, `HttpContext` | Moq mocks |
| `IServiceProvider` | Moq mock that returns InMemory context options, because `SeedData` creates the context itself |

The only change in the application is that `ShoppingSystemWebContext.Product` is now `virtual`: Moq can override virtual members only.

## 3. Controller tests

`ProductsController` is tested twice: as a unit with mocks, and over a SQLite database (`Database/ProductsControllerSqliteTests.cs`) to check what mocks cannot show, such as stored rows and query translation.

## 4. CRUD operations on a database

| File | Provider |
|------|----------|
| `Database/ProductCrudSqliteTests.cs` | SQLite in-memory |
| `Database/ProductCrudInMemoryTests.cs` | EF Core InMemory |

Every test gets its own database, and stored data is read back through a new context.

The application itself uses SQL Server, which these tests do not run. The schema is created from the current model with `EnsureCreated`, so the migrations are not tested.

## Defects found in the application

The application code was not fixed. Where a test pins one of these, it asserts the **current** behaviour, so fixing the defect will make that test fail and it should then be updated.

| Defect | Pinned by a test |
|--------|------------------|
| `DeleteConfirmed` with a missing id throws `ArgumentNullException` instead of returning `NotFound` | yes |
| `Edit` (POST) with id 0 inserts a new product | yes |
| `Create` accepts an `Id` sent by the client; a duplicate one causes an unhandled `DbUpdateException` (on SQLite) | yes |
| Page numbers below 1 are not validated | yes |
| `[Range(1, 1000)]` on `Price` rounds the value first, so 0.51 and 1000.5 are accepted | yes |
| Seed product "Milk" is shorter than the minimum title length of 5 | yes |
| Seed dates are parsed with the server culture (year 1479 under `th-TH`) | yes |
| Seed category is misspelled as "Grosary" | yes |
| `Product` has no concurrency token, so a stale update silently overwrites newer data | yes |
| `Index` pages without `OrderBy`, so the page order is not guaranteed | no |
| The Previous/Next links lose the search filter | no |
| The migration declares `Title` and `Category` as optional and unlimited, unlike the model | no |
| `GreetingController.Index` has no view | no |
