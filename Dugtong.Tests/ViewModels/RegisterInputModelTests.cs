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

    [Fact]
    public void YahooEmail_IsRejectedWithGmailMessage()
    {
        var m = Valid(); m.Email = "x@yahoo.com";
        var r = Validate(m);
        Assert.Contains(r, x => x.ErrorMessage == "Please use a Gmail address (@gmail.com) without a \"+\" alias.");
    }

    [Theory]
    [InlineData("0917123456")]
    [InlineData("091712345678")]
    [InlineData("12345678901")]
    public void BadMobile_IsRejected(string phone)
    {
        var m = Valid(); m.PhoneNumber = phone;
        Assert.True(HasError(Validate(m), nameof(RegisterInputModel.PhoneNumber)));
    }

    [Theory]
    [InlineData("09171234567")]
    [InlineData("+639171234567")]
    public void GoodMobile_IsAccepted(string phone)
    {
        var m = Valid(); m.PhoneNumber = phone;
        Assert.False(HasError(Validate(m), nameof(RegisterInputModel.PhoneNumber)));
    }

    [Fact]
    public void UncheckedConsent_IsRejected()
    {
        var m = Valid(); m.AgreeToPrivacyNotice = false;
        Assert.True(HasError(Validate(m), nameof(RegisterInputModel.AgreeToPrivacyNotice)));
    }

    [Fact]
    public void PasswordMismatch_IsRejected()
    {
        var m = Valid(); m.ConfirmPassword = "different";
        Assert.True(HasError(Validate(m), nameof(RegisterInputModel.ConfirmPassword)));
    }
}
