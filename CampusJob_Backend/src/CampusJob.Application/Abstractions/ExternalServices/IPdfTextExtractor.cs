namespace CampusJob.Application.Abstractions.ExternalServices;

/// <summary>Reads a PDF inside this system, so the file itself is never sent to the AI.</summary>
public interface IPdfTextExtractor
{
    /// <summary>The text layer, or null when there is not enough of it (scan, password, damaged file).</summary>
    string? Extract(byte[] pdf);
}
