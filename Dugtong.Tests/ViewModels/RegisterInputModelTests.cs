using System.ComponentModel.DataAnnotations;
using Dugtong.ViewModels;

namespace Dugtong.Tests.ViewModels;

public class RegisterInputModelTests
{
    private static List<ValidationResult> Validate(RegisterInputModel m)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(m, new ValidationContext(m), results, validateAllProperties: true);
        return results;
    }

    private static RegisterInputModel Valid() => new()
    {
        FullName = "Juan Test",
        Email = "juan.test@gmail.com",
        PhoneNumber = "09171234567",
        AddressLine = "1 Fake St, Brgy Sample",
        City = Dugtong.Models.Enums.MetroManilaCity.Manila,
        BloodType = Dugtong.Models.Enums.BloodType.OPositive,
        ProofType = Dugtong.Models.Enums.DocumentType.BloodDonorCard,
        Password = "Passw0rd!x",
        ConfirmPassword = "Passw0rd!x",
        AgreeToPrivacyNotice = true,
    };

    private static bool HasError(List<ValidationResult> r, string member) =>
        r.Any(x => x.MemberNames.Contains(member));

    [Test]
    public void YahooEmail_IsRejectedWithGmailMessage()
    {
        var m = Valid(); m.Email = "x@yahoo.com";
        var r = Validate(m);
        Assert.That(r.Any(x => x.ErrorMessage == "Please use a Gmail address (@gmail.com) without a \"+\" alias."), Is.True);
    }

    [TestCase("0917123456")]
    [TestCase("091712345678")]
    [TestCase("12345678901")]
    public void BadMobile_IsRejected(string phone)
    {
        var m = Valid(); m.PhoneNumber = phone;
        Assert.That(HasError(Validate(m), nameof(RegisterInputModel.PhoneNumber)), Is.True);
    }

    [TestCase("09171234567")]
    [TestCase("+639171234567")]
    public void GoodMobile_IsAccepted(string phone)
    {
        var m = Valid(); m.PhoneNumber = phone;
        Assert.That(HasError(Validate(m), nameof(RegisterInputModel.PhoneNumber)), Is.False);
    }

    [Test]
    public void UncheckedConsent_IsRejected()
    {
        var m = Valid(); m.AgreeToPrivacyNotice = false;
        Assert.That(HasError(Validate(m), nameof(RegisterInputModel.AgreeToPrivacyNotice)), Is.True);
    }

    [Test]
    public void PasswordMismatch_IsRejected()
    {
        var m = Valid(); m.ConfirmPassword = "different";
        Assert.That(HasError(Validate(m), nameof(RegisterInputModel.ConfirmPassword)), Is.True);
    }
}
