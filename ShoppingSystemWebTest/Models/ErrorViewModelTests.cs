using ShoppingSystemWeb.Models;

namespace ShoppingSystemWebTest.Models
{
    [TestFixture]
    public class ErrorViewModelTests
    {
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase(" ", true)]
        [TestCase("request-1", true)]
        public void ShowRequestId_RequestId_IsTrueOnlyWhenNotNullOrEmpty(string? requestId, bool expected)
        {
            var model = new ErrorViewModel { RequestId = requestId };

            var result = model.ShowRequestId;

            Assert.That(result, Is.EqualTo(expected));
        }
    }
}
