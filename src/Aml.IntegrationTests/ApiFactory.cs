using Aml.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Aml.IntegrationTests
{
    public class ApiFactory : WebApplicationFactory<Program>
    {
        private const string TestConnectionString = 
            "Server=localhost\\MSSQLSERVER01;Database=AmlTestDb;Trusted_Connection=True;TrustServerCertificate=True;";

        public ApiFactory()
        {
            var options = new DbContextOptionsBuilder<AmlDbContext>()
                .UseSqlServer(TestConnectionString)
                .Options;

            using var db = new AmlDbContext(options);
            db.Database.EnsureDeleted();
            db.Database.Migrate();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:AmlDb", TestConnectionString);
            builder.UseSetting("Jwt:Key", "test-key-test-key-test-key-test-key-12345");
        }
    }
}