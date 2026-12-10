namespace Dugtong.ViewModels;

/// <summary>One section of a static legal page (Privacy, Safety, Terms). Text is plain and HTML-encoded on render.</summary>
public sealed record LegalSection(string Id, string Heading, IReadOnlyList<string> Paragraphs, IReadOnlyList<string>? Bullets = null)
{
    public LegalSection(string id, string heading, string paragraph, IReadOnlyList<string>? bullets = null)
        : this(id, heading, [paragraph], bullets) { }
}
