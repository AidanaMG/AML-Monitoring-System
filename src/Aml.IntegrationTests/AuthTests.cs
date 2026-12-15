using System.Net;
using System.Net.Http.Json;

namespace Aml.IntegrationTests
{
    [Collection("Api")]
    public class AuthTests
    {
        private readonly HttpClient _client;

        public AuthTests(ApiFactory factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task Login_WrongPassword_Returns401()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login",
                new { userName = "Administrator", password = "wrong"});

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }


        [Fact]
        public async Task Login_CorrectPassword_ReturnsToken()
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login",
                new { userName = "Administrator", password = "Admin123!" });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("token", body);
        }


        [Fact]
        public async Task GetAlerts_WithoutToken_Returns401()
        {
            var response = await _client.GetAsync("/api/alerts");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}