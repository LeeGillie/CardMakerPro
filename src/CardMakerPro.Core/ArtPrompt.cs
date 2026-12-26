namespace CardMakerPro;

/// <summary>Wording to paste into ChatGPT (or another picture generator) for art that engraves well.</summary>
public static class ArtPrompt
{
    public const string Requirements =
        "Landscape, 8:5 aspect ratio, full-bleed grayscale photo-realistic image with strong contrast, true blacks and bright highlights. " +
        "Keep all important detail at least 5% in from every edge. No border, frame, text, logos or mockup of a card.";

    /// <summary>The complete request.</summary>
    /// <param name="subject">What the picture shows, in the user's words.</param>
    /// <param name="room">Where lettering will go, or null for none.</param>
    public static string Build(string? subject, string? room = null, bool hasQr = false)
    {
        var s = new System.Text.StringBuilder("Create an image");
        subject = subject?.Trim().TrimEnd('.');
        s.Append(string.IsNullOrEmpty(subject) ? " of [describe your picture here]. " : $" of {subject}. ");
        s.Append(Requirements);
        if (room is not null) s.Append($" Keep the {room} of the image dark and nearly empty, fading to black, so lettering can go there.");
        if (hasQr) s.Append(" Also leave a plain dark area about one seventh of the width in the lower left corner for a small code.");
        return s.ToString();
    }
}
