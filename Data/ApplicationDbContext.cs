using Dugtong.Models;
using Dugtong.Models.Enums;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
    {
        public DbSet<DonorProfile> DonorProfiles => Set<DonorProfile>();
        public DbSet<AccountVerification> AccountVerifications => Set<AccountVerification>();
        public DbSet<VerificationDocument> VerificationDocuments => Set<VerificationDocument>();
        public DbSet<UploadedFile> UploadedFiles => Set<UploadedFile>();
        public DbSet<BloodRequest> BloodRequests => Set<BloodRequest>();
        public DbSet<DonationResponse> DonationResponses => Set<DonationResponse>();
        public DbSet<DonationHistory> DonationHistories => Set<DonationHistory>();
        public DbSet<BloodBank> BloodBanks => Set<BloodBank>();
        public DbSet<BloodDrive> BloodDrives => Set<BloodDrive>();
        public DbSet<Story> Stories => Set<Story>();

        /// <summary>ASP.NET Core Data Protection keys (sign-in cookies, antiforgery), kept here so they survive restarts.</summary>
        public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            base.OnModelCreating(b);

            b.Entity<ApplicationUser>(e =>
            {
                e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
                e.Property(u => u.AddressLine).HasMaxLength(200).IsRequired();
                e.Property(u => u.Latitude).HasPrecision(8, 5);
                e.Property(u => u.Longitude).HasPrecision(8, 5);
                e.Property(u => u.ActiveMode).HasDefaultValue(AccountMode.Donor);
            });

            b.Entity<DonorProfile>(e =>
            {
                e.HasIndex(x => x.UserId).IsUnique();
                e.HasIndex(x => new { x.IsAvailable, x.BloodType });
                e.HasOne(x => x.User).WithOne(u => u.DonorProfile)
                 .HasForeignKey<DonorProfile>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            b.Entity<AccountVerification>(e =>
            {
                e.HasIndex(x => new { x.UserId, x.SubmittedAt });
                e.HasIndex(x => x.Status);
                e.HasOne(x => x.User).WithMany(u => u.VerificationsSubmitted)
                 .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Admin).WithMany(u => u.VerificationsReviewed)
                 .HasForeignKey(x => x.AdminId).OnDelete(DeleteBehavior.Restrict);
                e.Property(x => x.Remarks).HasMaxLength(500);
            });

            b.Entity<VerificationDocument>(e =>
            {
                e.HasIndex(x => x.StoredFileName).IsUnique();
                e.Property(x => x.StoredFileName).HasMaxLength(100).IsRequired();
                e.Property(x => x.OriginalFileName).HasMaxLength(255);
                e.Property(x => x.ContentType).HasMaxLength(100);
                e.HasOne(x => x.AccountVerification).WithMany(v => v.Documents)
                 .HasForeignKey(x => x.AccountVerificationId).OnDelete(DeleteBehavior.Cascade);
            });

            // File bytes live in their own table so loading documents never drags the blobs along (D-43).
            // No FK to VerificationDocuments: the file is written before the document row that names it.
            b.Entity<UploadedFile>(e =>
            {
                e.HasKey(x => x.StoredFileName);
                e.Property(x => x.StoredFileName).HasMaxLength(100);
                e.Property(x => x.Content).IsRequired();
                e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            });

            b.Entity<BloodRequest>(e =>
            {
                e.HasIndex(x => new { x.Status, x.Deadline });
                e.HasIndex(x => x.RequesterId);
                e.HasOne(x => x.Requester).WithMany(u => u.BloodRequests)
                 .HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
                e.Property(x => x.Latitude).HasPrecision(8, 5);
                e.Property(x => x.Longitude).HasPrecision(8, 5);
                e.HasOne(x => x.RemovedBy).WithMany()
                 .HasForeignKey(x => x.RemovedById).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.BloodBank).WithMany(x => x.BloodRequests)
                 .HasForeignKey(x => x.BloodBankId).OnDelete(DeleteBehavior.SetNull);
                e.HasIndex(x => x.BloodBankId);
                e.Property(x => x.RemovalReason).HasMaxLength(500);
                e.Property(x => x.PatientInitials).HasMaxLength(10).IsRequired();
                e.Property(x => x.Hospital).HasMaxLength(150).IsRequired();
                e.ToTable(t => t.HasCheckConstraint("CK_BloodRequest_Units", "[UnitsNeeded] BETWEEN 1 AND 10"));
            });

            b.Entity<DonationResponse>(e =>
            {
                e.HasIndex(x => new { x.DonorProfileId, x.BloodRequestId }).IsUnique();
                e.HasOne(x => x.DonorProfile).WithMany(d => d.DonationResponses)
                 .HasForeignKey(x => x.DonorProfileId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.BloodRequest).WithMany(r => r.DonationResponses)
                 .HasForeignKey(x => x.BloodRequestId).OnDelete(DeleteBehavior.Restrict);
            });

            b.Entity<DonationHistory>(e =>
            {
                e.HasIndex(x => new { x.DonorProfileId, x.DonationDate });
                e.Property(x => x.DonationDate).HasColumnType("date");
                e.Property(x => x.DonationType).HasMaxLength(50).HasDefaultValue("Whole Blood");
                e.HasOne(x => x.DonorProfile).WithMany(d => d.DonationHistories)
                 .HasForeignKey(x => x.DonorProfileId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.BloodRequest).WithMany(r => r.DonationHistories)
                 .HasForeignKey(x => x.BloodRequestId).OnDelete(DeleteBehavior.Restrict);
            });

            b.Entity<BloodBank>(e =>
            {
                e.HasIndex(x => x.City);
                e.Property(x => x.Name).HasMaxLength(150).IsRequired();
                e.Property(x => x.AddressLine).HasMaxLength(200);
                e.Property(x => x.City).HasMaxLength(80).IsRequired();
                e.Property(x => x.Latitude).HasPrecision(8, 5);
                e.Property(x => x.Longitude).HasPrecision(8, 5);
                e.Property(x => x.Phone).HasMaxLength(40);
                e.Property(x => x.Hours).HasMaxLength(120);
            });

            b.Entity<BloodDrive>(e =>
            {
                e.HasIndex(x => x.EndsAt);
                e.Property(x => x.Title).HasMaxLength(150).IsRequired();
                e.Property(x => x.Organizer).HasMaxLength(150);
                e.Property(x => x.Venue).HasMaxLength(200).IsRequired();
                e.Property(x => x.City).HasMaxLength(80).IsRequired();
                e.Property(x => x.Latitude).HasPrecision(8, 5);
                e.Property(x => x.Longitude).HasPrecision(8, 5);
                e.Property(x => x.Details).HasMaxLength(1000);
            });

            b.Entity<Story>(e =>
            {
                e.HasIndex(x => new { x.IsPublished, x.PublishedAt });
                e.Property(x => x.Title).HasMaxLength(150).IsRequired();
                e.Property(x => x.Body).HasMaxLength(1500).IsRequired();
                e.Property(x => x.PhotoKey).HasMaxLength(40);
            });
        }
    }
}
