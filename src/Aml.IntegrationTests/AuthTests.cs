using System.Net;
using System.Net.Http.Json;

namespace Aml.IntegrationTests
{
    public class AuthTests : IClassFixture<ApiFactory>
    {
        private readonly HttpClient _client;

        public AuthTests(ApiFactory factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task Login_WrongPassword_Return401()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login",
                new { userName = "Administrator", password = "wrong"});

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
