using Microsoft.AspNetCore.Mvc;
using ShoppingSystemWeb.Controllers;

namespace ShoppingSystemWebTest.Controllers
{
    [TestFixture]
    public class GreetingControllerTests
    {
        [Test]
        public void Index_ReturnsDefaultView()
        {
            using var controller = new GreetingController();

            var result = controller.Index();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(((ViewResult)result).ViewName, Is.Null);
        }
    }
}
