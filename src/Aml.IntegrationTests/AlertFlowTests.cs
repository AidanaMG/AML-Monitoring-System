using Aml.Domain.Entities;
using Aml.Domain.Enums;
using Aml.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Aml.IntegrationTests
{
    [Collection("Api")]
    public class AlertFlowTests
    {
        private readonly HttpClient _client;
        private readonly ApiFactory _factory;

        public AlertFlowTests(ApiFactory factory)
        {
            _factory = factory;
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
        public async Task Watchlist_Client_Blocked_Then_FalsePositive_Restores()
        {
            // DATA
            var (clientId, txId) = await CreateClientWithTransaction(onWatchlist: true);

            // SCREENING AS ADMIN
            await LoginAs("Administrator", "Admin123!");
            var screeningResponse = await _client.PostAsync($"/api/screening/{txId}", null);
            Assert.Equal(HttpStatusCode.OK, screeningResponse.StatusCode);


            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();
                var client = await db.Clients.FirstAsync(c => c.Id == clientId);

                Assert.Equal(ClientStatus.Blocked, client.Status);
            }


            // ALERT IS CREATED
            int alertId;

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();
                var alert = await db.Alerts.FirstAsync(a => a.TransactionId == txId);
                alertId = alert.Id;
            }


            // OFFICER TAKES AN ALERT AND RESOLVES AS FALSE POSITIVE
            await LoginAs("ComplianceOfficer", "Officer123!");
            var takeResponse = await _client.PatchAsync($"/api/alerts/{alertId}/take", null);
            Assert.Equal(HttpStatusCode.OK, takeResponse.StatusCode);

            var resolveResponse = await _client.PatchAsJsonAsync($"/api/alerts/{alertId}/resolve", 
                new { status = "FalsePositive", comment = "test"});
            Assert.Equal(HttpStatusCode.OK, resolveResponse.StatusCode);


            // CLIENT IS ACTIVE
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();
                var client = await db.Clients.FirstAsync(c => c.Id == clientId);

                Assert.Equal(ClientStatus.Active, client.Status);
                Assert.False(client.IsFlagged);
            }
        }


        [Fact]
        public async Task CleanClient_NotBlocked_NoAlert()
        {
            var (clientId, txId) = await CreateClientWithTransaction(onWatchlist: false);

            await LoginAs("Administrator", "Admin123!");
            var screeningResponse = await _client.PostAsync($"/api/screening/{txId}", null);
            Assert.Equal(HttpStatusCode.OK, screeningResponse.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();

            Assert.Equal(0, await db.Alerts.CountAsync(a => a.TransactionId == txId));
            var client = await db.Clients.FirstAsync(c => c.Id == clientId);
            var account = await db.Accounts.FirstAsync(a => a.ClientId == clientId);
            var transaction = await db.Transactions.FirstAsync(t => t.Id == txId);
            
            Assert.Equal(ClientStatus.Active, client.Status);
            Assert.Equal(AccountStatus.Active, account.Status);
            Assert.Equal(TransactionStatus.Pending, transaction.Status);
        }


        [Fact]
        public async Task Screening_Twice_CreatesOneAlert()
        {
            var (_, txId) = await CreateClientWithTransaction(onWatchlist: true);

            await LoginAs("Administrator", "Admin123!");
            await _client.PostAsync($"/api/screening/{txId}", null);
            var screeningResponse = await _client.PostAsync($"/api/screening/{txId}", null);
            Assert.Equal(HttpStatusCode.OK, screeningResponse.StatusCode);
           
            await _client.PostAsync($"/api/screening/{txId}", null);
            var screeningSecondResponse = await _client.PostAsync($"/api/screening/{txId}", null);
            Assert.Equal(HttpStatusCode.OK, screeningSecondResponse.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();

            Assert.Equal(1, await db.Alerts.CountAsync(a => a.TransactionId == txId));

        }


        [Fact]
        public async Task AlertResolve_AnotherOfficer_ReturnsConflict()
        {
            var user = new User
            {
                UserName = "AnotherOfficer",
                PasswordHash = new PasswordHasher<User>().HashPassword(null!, "AnotherOfficer123!"),
                Role = UserRole.Officer,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();
            db.Users.Add(user);
            await db.SaveChangesAsync();

            var (clientId, txId) = await CreateClientWithTransaction(onWatchlist: true);
            await LoginAs("Administrator", "Admin123!");
            var screeningResponse = await _client.PostAsync($"/api/screening/{txId}", null);
            Assert.Equal(HttpStatusCode.OK, screeningResponse.StatusCode);

            var alert = await db.Alerts.FirstAsync(a => a.TransactionId == txId);
            int alertId = alert.Id;

            await LoginAs("ComplianceOfficer", "Officer123!");
            var takeResponse = await _client.PatchAsync($"/api/alerts/{alertId}/take", null);
            Assert.Equal(HttpStatusCode.OK, takeResponse.StatusCode);

            await LoginAs("AnotherOfficer", "AnotherOfficer123!");
            var resolveResponse = await _client.PatchAsJsonAsync($"/api/alerts/{alertId}/resolve",
                new { status = "FalsePositive", comment = "test" });
            Assert.Equal(HttpStatusCode.Conflict, resolveResponse.StatusCode);

        }

        private async Task<(int clientId, int txId)> CreateClientWithTransaction(bool onWatchlist)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AmlDbContext>();

            var country = await db.Countries.OrderBy(c => c.Id).FirstAsync();

            var client = new Client
            {
                Id = 0,
                Name = "Name",
                Surname = "Surname",
                Patronymic = "Patronymic",
                Iin = "000000000000",
                Status = ClientStatus.Active,
                DateOfBirth = new DateTime(1990, 1, 1),
                Citizenship = "Kazakhstan",
                CountryId = country.Id,
                Address = "Test street",
                PhoneNumber = "+77777777777",
                RiskLevel = RiskLevel.Medium,
                JoinDate = DateTime.Now,
                PepStatus = PepStatus.NonPep,
                PepPosition = null,
                PepSince = null,
                IsFlagged = false,
                ScoringValue = 0,
                ScoringRole = null
            };

            db.Clients.Add(client);
            await db.SaveChangesAsync();

            var account = new Account
            {
                Id = 0,
                ClientId = client.Id,
                Type = AccountType.Card,
                AccountNumber = "KZTEST001",
                Currency = "KZT",
                Balance = 1000,
                Status = AccountStatus.Active,
                CreatedAt = DateTime.Now,
                CardNumber = "1234567890123456"
            };

            db.Accounts.Add(account);
            await db.SaveChangesAsync();

            var transaction = new Transaction
            {
                Id = 0,
                Type = TransactionType.Salary,
                Direction = TransactionDirection.Credit,
                Status = TransactionStatus.Pending,
                Amount = 100_000,
                AmountKzt = 100_000,
                Currency = account.Currency,
                TransactionDate = DateTime.Now,
                TransactionCountryId = null,
                FromAccountId = null,
                FromAccountNumber = null,
                FromCardNumber = null,
                ToAccountId = account.Id,
                ToAccountNumber = account.AccountNumber,
                ToCardNumber = account.CardNumber,
                CounterpartyBank = "TestBank",
                CounterpartyCountryId = null,
                MerchantId = null,
                MerchantName = null,
                CounterpartyName = "TestEmployer",
                IsFlagged = false
            };
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync();

            if(onWatchlist)
            {
                var watchlist = new WatchList
                {
                    ClientId = client.Id,
                    ListType = ListType.WorldSanctions,
                    Source = "OFAC",
                    Reason = "Sanctions list match",
                    AddedDate = DateTime.Now,
                    AddedBy = "U.S. Department of the State"
                };
               
                db.WatchLists.Add(watchlist);
                await db.SaveChangesAsync();
            }

            return (client.Id, transaction.Id);
        }
    }
}