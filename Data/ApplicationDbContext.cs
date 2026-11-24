using Dugtong.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<DonorProfile> DonorProfiles => Set<DonorProfile>();
        public DbSet<AccountVerification> AccountVerifications => Set<AccountVerification>();
        public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();
    }
}
