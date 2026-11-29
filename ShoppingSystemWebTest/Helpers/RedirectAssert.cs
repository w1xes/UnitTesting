using Microsoft.AspNetCore.Mvc;
using ShoppingSystemWeb.Controllers;

namespace ShoppingSystemWebTest.Helpers
{
    internal static class RedirectAssert
    {
        // Expects a redirect to the Index action of the same controller.
        public static void ToIndex(IActionResult result)
        {
            Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
            var redirect = (RedirectToActionResult)result;
            Assert.That(redirect.ActionName, Is.EqualTo(nameof(ProductsController.Index)));
            Assert.That(redirect.ControllerName, Is.Null);
        }
    }
}
