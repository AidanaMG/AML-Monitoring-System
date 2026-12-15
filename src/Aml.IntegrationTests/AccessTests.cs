using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Aml.IntegrationTests
{
    [Collection("Api")]
    public class AccessTests
    {
        private readonly HttpClient _client;

        public AccessTests(ApiFactory factory)
        {
            _client = factory.CreateClient();
        }

        private async Task LoginAs(string userName, string password)
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login",
                new { userName, password });
            var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
            _client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", body!.Token);
        }

        private record LoginResponse(string Token);


        [Fact]
        public async Task Screening_AsOfficer_Returns403()
        {
            await LoginAs("ComplianceOfficer", "Officer123!");

            var response = await _client.PostAsync("/api/screening/18", null);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }
}