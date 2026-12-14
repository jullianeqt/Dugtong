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

    [Test]
    public void Rejected_ShowsRemarksAndAllowsResubmit()
    {
        var vm = VerificationStatusViewModel.From(Make(VerificationStatus.Rejected, "Blurry ID"));
        Assert.That(vm.Remarks, Is.EqualTo("Blurry ID"));
        Assert.That(vm.CanResubmit, Is.True);
        Assert.That(vm.NeedsDocuments, Is.False);
        Assert.That(vm.Documents.Count, Is.EqualTo(2));
    }

    [TestCase(VerificationStatus.Pending)]
    [TestCase(VerificationStatus.Approved)]
    public void NotRejected_HidesRemarksAndResubmit(VerificationStatus status)
    {
        var vm = VerificationStatusViewModel.From(Make(status, "stale remarks"));
        Assert.That(vm.Remarks, Is.Null);
        Assert.That(vm.CanResubmit, Is.False);
    }

    [Test]
    public void PendingWithoutDocuments_NeedsDocuments()
    {
        var vm = VerificationStatusViewModel.From(Make(VerificationStatus.Pending, null, docs: 0));
        Assert.That(vm.NeedsDocuments, Is.True);
    }
}
