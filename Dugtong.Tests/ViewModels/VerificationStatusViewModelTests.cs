using Dugtong.Models;
using Dugtong.Models.Enums;
using Dugtong.ViewModels;

namespace Dugtong.Tests.ViewModels;

public class VerificationStatusViewModelTests
{
    private static AccountVerification Make(VerificationStatus status, string? remarks, int docs = 2)
    {
        var v = new AccountVerification
        {
            Status = status, Remarks = remarks, SubmittedAt = new DateTime(2026, 11, 25),
            DeclaredBloodType = BloodType.OPositive,
        };
        for (var i = 1; i <= docs; i++)
            v.Documents.Add(new VerificationDocument
            {
                VerificationDocumentId = i, DocumentType = DocumentType.GovernmentId, OriginalFileName = $"f{i}.pdf",
            });
        return v;
    }

    [Fact]
    public void Rejected_ShowsRemarksAndAllowsResubmit()
    {
        var vm = VerificationStatusViewModel.From(Make(VerificationStatus.Rejected, "Blurry ID"));
        Assert.Equal("Blurry ID", vm.Remarks);
        Assert.True(vm.CanResubmit);
        Assert.False(vm.NeedsDocuments);
        Assert.Equal(2, vm.Documents.Count);
    }

    [Theory]
    [InlineData(VerificationStatus.Pending)]
    [InlineData(VerificationStatus.Approved)]
    public void NotRejected_HidesRemarksAndResubmit(VerificationStatus status)
    {
        var vm = VerificationStatusViewModel.From(Make(status, "stale remarks"));
        Assert.Null(vm.Remarks);
        Assert.False(vm.CanResubmit);
    }

    [Fact]
    public void PendingWithoutDocuments_NeedsDocuments()
    {
        var vm = VerificationStatusViewModel.From(Make(VerificationStatus.Pending, null, docs: 0));
        Assert.True(vm.NeedsDocuments);
    }
}
