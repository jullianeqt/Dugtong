using System.ComponentModel.DataAnnotations;
using Dugtong.Models.Enums;

namespace Dugtong.Models;

/// <summary>
/// Metadata for a file uploaded with an <see cref="AccountVerification"/>.
/// The file itself lives under App_Data/uploads, outside wwwroot.
/// </summary>
public class VerificationDocument
{
    public int VerificationDocumentId { get; set; }

    public int AccountVerificationId { get; set; }

    public AccountVerification AccountVerification { get; set; } = null!;

    public DocumentType DocumentType { get; set; }

    /// <summary>Relative path of the file on disk, e.g. 2026/11/{guid}.pdf. Unique.</summary>
    [MaxLength(100)]
    public string StoredFileName { get; set; } = "";

    /// <summary>For display only. Never used as a path.</summary>
    [MaxLength(255)]
    public string OriginalFileName { get; set; } = "";

    [MaxLength(100)]
    public string ContentType { get; set; } = "";

    public long SizeBytes { get; set; }

    public DateTime UploadedAt { get; set; }
}
