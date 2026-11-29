using System.Diagnostics;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using ShoppingSystemWeb.Controllers;
using ShoppingSystemWeb.Models;

namespace ShoppingSystemWebTest.Controllers
{
    [TestFixture]
    public class HomeControllerTests
    {
        private HomeController _controller = null!;
        private Activity? _originalActivity;

        [SetUp]
        public void SetUp()
        {
            _originalActivity = Activity.Current;
            _controller = new HomeController(Mock.Of<ILogger<HomeController>>());
        }

        [TearDown]
        public void TearDown()
        {
            Activity.Current = _originalActivity;
            _controller.Dispose();
        }

        [Test]
        public void Index_WhenCalled_ReturnsDefaultView()
        {
            var result = _controller.Index();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.Null);
        }

        [Test]
        public void Privacy_WhenCalled_ReturnsDefaultView()
        {
            var result = _controller.Privacy();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.Null);
        }

        [Test]
        public void Error_WithoutCurrentActivity_UsesTraceIdentifierAsRequestId()
        {
            Activity.Current = null;
            var httpContextMock = new Mock<HttpContext>();
            httpContextMock.Setup(c => c.TraceIdentifier).Returns("trace-123");
            _controller.ControllerContext = new ControllerContext { HttpContext = httpContextMock.Object };

            var result = _controller.Error();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var view = (ViewResult)result;
            Assert.That(view.ViewName, Is.Null);
            Assert.That(view.Model, Is.InstanceOf<ErrorViewModel>());
            var model = (ErrorViewModel)view.Model!;
            Assert.That(model.RequestId, Is.EqualTo("trace-123"));
            Assert.That(model.ShowRequestId, Is.True);
        }

        [Test]
        public void Error_WithCurrentActivity_UsesActivityIdAsRequestId()
        {
            var httpContextMock = new Mock<HttpContext>();
            httpContextMock.Setup(c => c.TraceIdentifier).Returns("mocked-trace");
            _controller.ControllerContext = new ControllerContext { HttpContext = httpContextMock.Object };
            using var activity = new Activity("HomeControllerTests").Start();

            var view = (ViewResult)_controller.Error();

            var model = (ErrorViewModel)view.Model!;
            Assert.That(model.RequestId, Is.EqualTo(activity.Id));
            Assert.That(model.ShowRequestId, Is.True);
            // The activity id takes priority, so the fallback must not be evaluated.
            httpContextMock.VerifyGet(c => c.TraceIdentifier, Times.Never);
        }

        [Test]
        public void Error_ResponseCacheAttribute_DisablesCaching()
        {
            var attribute = typeof(HomeController)
                .GetMethod(nameof(HomeController.Error))!
                .GetCustomAttribute<ResponseCacheAttribute>();

            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute!.Duration, Is.Zero);
            Assert.That(attribute.Location, Is.EqualTo(ResponseCacheLocation.None));
            Assert.That(attribute.NoStore, Is.True);
        }
    }
}
