using Dugtong.Models.Enums;

namespace Dugtong.ViewModels;

/// <summary>One completed donation. Which fields are filled depends on the page (Mine or Received).</summary>
public class DonationHistoryItemViewModel
{
    public int DonationHistoryId { get; set; }
    public DateOnly DonationDate { get; set; }
    public string Hospital { get; set; } = "";
    public string DonationType { get; set; } = "";

    /// <summary>The blood type the request asked for.</summary>
    public string? RequestBloodType { get; set; }

    /// <summary>Mine: status of the request the donation was for.</summary>
    public RequestStatus? RequestStatus { get; set; }

    /// <summary>Received: the donor's full name (the requester is entitled to it after an accepted donation).</summary>
    public string? DonorFullName { get; set; }

    /// <summary>Received: the donor's blood type.</summary>
    public string? DonorBloodType { get; set; }
}

/// <summary>"My donations": what the current user gave, plus their cooldown summary.</summary>
public class MyDonationsViewModel
{
    public IReadOnlyList<DonationHistoryItemViewModel> Items { get; set; } = [];
    public DateOnly? LastDonationDate { get; set; }
    public DateOnly? NextEligibleDate { get; set; }
    public bool InCooldown { get; set; }
}

/// <summary>"Received donations": donations completed for the current user's requests.</summary>
public class ReceivedDonationsViewModel
{
    public IReadOnlyList<DonationHistoryItemViewModel> Items { get; set; } = [];
}
