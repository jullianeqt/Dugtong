using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Dugtong.Models.Enums;

public static class EnumDisplayExtensions
{
    public static string GetDisplayName(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        var display = member?.GetCustomAttribute<DisplayAttribute>();
        return display?.GetName() ?? value.ToString();
    }
}

public static class DocumentTypeExtensions
{
    public static bool IsBloodTypeProof(this DocumentType t) =>
        t is DocumentType.BloodDonorCard
          or DocumentType.MedicalCertificate
          or DocumentType.BloodTypeCertification;
}
