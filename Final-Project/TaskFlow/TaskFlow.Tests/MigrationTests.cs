using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using Xunit;

namespace TaskFlow.Tests
{
    public class MigrationTests
    {
        // The migrations (hand-written) must describe exactly the current model: no connection needed
        [Fact]
        public void Migrations_MatchTheCurrentModel_NoPendingChanges()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=(local);Database=none;Trusted_Connection=True;TrustServerCertificate=True")
                .Options;
            using var ctx = new AppDbContext(options);

            Assert.False(ctx.Database.HasPendingModelChanges());
        }
    }
}
