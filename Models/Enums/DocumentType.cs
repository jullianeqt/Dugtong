using System.ComponentModel.DataAnnotations;

namespace Dugtong.Models.Enums;

public enum DocumentType
{
    [Display(Name = "Government ID")]
    GovernmentId = 0,

    [Display(Name = "Blood Donor Card")]
    BloodDonorCard = 1,

    [Display(Name = "Medical Certificate")]
    MedicalCertificate = 2,

    [Display(Name = "Blood Type Certification")]
    BloodTypeCertification = 3,
}
