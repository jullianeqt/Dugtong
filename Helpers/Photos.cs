namespace Dugtong.Helpers;

/// <summary>A documentary photo shipped in wwwroot/img/photos, with the credit its licence asks for.</summary>
public sealed record PhotoInfo(string Key, string File, string Title, string Artist, string License, string SourceUrl)
{
    public string Url => $"~/img/photos/{File}";

    /// <summary>CC BY-SA photos must show the author and licence wherever they are used.</summary>
    public bool NeedsAttribution => License.StartsWith("CC BY", StringComparison.Ordinal);
}

/// <summary>
/// The photos carried over from the design prototype. All come from Wikimedia Commons under the
/// licence listed; the Photo credits page reads this list, so add new photos here first.
/// </summary>
public static class Photos
{
    public static readonly PhotoInfo Bayanihan = new("bayanihan", "bayanihan-field.jpg", "Bayanihan 1", "Bonvallite", "CC BY-SA 3.0",
        "https://commons.wikimedia.org/wiki/File:Bayanihan_1.JPG");
    public static readonly PhotoInfo Beds = new("beds", "blood-drive-beds.jpg", "Bloodletting, Philippine Red Cross, SM City Baliuag (03)", "Judgefloro", "CC0",
        "https://commons.wikimedia.org/wiki/File:09104jfBloodletting_Blood_donation_Philippine_Red_Cross_SM_City_Baliuagfvf_03.jpg");
    public static readonly PhotoInfo Nurse = new("nurse", "blood-drive-nurse.jpg", "Bloodletting, Philippine Red Cross, SM City Baliuag (07)", "Judgefloro", "CC0",
        "https://commons.wikimedia.org/wiki/File:09104jfBloodletting_Blood_donation_Philippine_Red_Cross_SM_City_Baliuagfvf_07.jpg");
    public static readonly PhotoInfo Registration = new("registration", "blood-drive-registration.jpg", "Bloodletting, Philippine Red Cross, SM City Baliuag (08)", "Judgefloro", "CC0",
        "https://commons.wikimedia.org/wiki/File:09104jfBloodletting_Blood_donation_Philippine_Red_Cross_SM_City_Baliuagfvf_08.jpg");
    public static readonly PhotoInfo Screening = new("screening", "blood-drive-screening.jpg", "Bloodletting, Philippine Red Cross, SM City Baliuag (11)", "Judgefloro", "CC0",
        "https://commons.wikimedia.org/wiki/File:09104jfBloodletting_Blood_donation_Philippine_Red_Cross_SM_City_Baliuagfvf_11.jpg");
    public static readonly PhotoInfo Medtech = new("medtech", "prc-medtech.jpg", "Philippine National Red Cross medical technician draws blood", "U.S. Navy, PH1 Michael R. McCormick", "Public domain",
        "https://commons.wikimedia.org/wiki/File:US_Navy_060531-N-3931M-035_Jennifer_E._Marcos,_a_medical_technician_and_chapter_service_representative_for_the_Philippine_National_Red_Cross,_draws_blood.jpg");
    public static readonly PhotoInfo Barangay = new("barangay", "barangay-hall.jpg", "Facade of West Rembo Barangay Hall", "Typhoonseeker", "CC0",
        "https://commons.wikimedia.org/wiki/File:Facade_of_West_Rembo_Barangay_Hall.jpg");
    public static readonly PhotoInfo Jeepney = new("jeepney", "jeepney.jpg", "Jeepney in Metro Manila 2025 01", "Aliceinthealice", "CC0",
        "https://commons.wikimedia.org/wiki/File:Jeepney_in_Metro_Manila_2025_01.jpg");
    public static readonly PhotoInfo Hospital = new("hospital", "pgh-entrance.jpg", "Entrance to the Philippine General Hospital", "Zenji89 (transferred by Ymblanter)", "Public domain",
        "https://commons.wikimedia.org/wiki/File:Entrance_to_the_Philippine_General_Hospital.JPG");

    public static IReadOnlyList<PhotoInfo> All { get; } = [Bayanihan, Beds, Nurse, Registration, Screening, Medtech, Barangay, Jeepney, Hospital];
}

/// <summary>Model for the shared _Photo partial.</summary>
public sealed record PhotoFigure(PhotoInfo Photo, string Alt, string? Caption = null, string Ratio = "4x3");
