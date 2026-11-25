using Dugtong.Data;
using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.Services;
using Microsoft.EntityFrameworkCore;

namespace Dugtong.Tests.Services;

public class AccountVerificationServiceTests
{
    private static ApplicationDbContext NewDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options);

    [Fact]
    public async Task CreatePendingAsync_AddsOnePendingVerificationWithTwoDocuments()
    {
        await using var db = NewDb();
        var user = new ApplicationUser { Id = "u1", UserName = "a@gmail.com" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var sut = new AccountVerificationService(db);

        var result = await sut.CreatePendingAsync("u1", BloodType.ONegative,
        [
            new NewVerificationDocument(DocumentType.GovernmentId,
                new StoredFile("2026/11/a.png", "id.png", "image/png", 10)),
            new NewVerificationDocument(DocumentType.BloodDonorCard,
                new StoredFile("2026/11/b.pdf", "card.pdf", "application/pdf", 20)),
        ]);

        Assert.Equal(VerificationStatus.Pending, result.Status);
        Assert.Equal(BloodType.ONegative, result.DeclaredBloodType);
        Assert.Null(result.AdminId);
        Assert.Equal(1, await db.AccountVerifications.CountAsync());
        var docs = await db.VerificationDocuments.OrderBy(d => d.DocumentType).ToListAsync();
        Assert.Equal(2, docs.Count);
        Assert.Equal(DocumentType.GovernmentId, docs[0].DocumentType);
        Assert.Equal("2026/11/b.pdf", docs[1].StoredFileName);
        Assert.Equal(20, docs[1].SizeBytes);
    }
}
