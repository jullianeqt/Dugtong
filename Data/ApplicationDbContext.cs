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
        public DbSet<BloodRequest> BloodRequests => Set<BloodRequest>();
        public DbSet<DonationResponse> DonationResponses => Set<DonationResponse>();
        public DbSet<DonationHistory> DonationHistories => Set<DonationHistory>();
    }
}
