using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace CampusJob.Infrastructure.Integrations.Documents;

public sealed class PdfPigTextExtractor : IPdfTextExtractor
{
    public const int MaxPages = 10;
    public const int MaxCharacters = 20_000;
    public const int MinLetters = 100;

    public string? Extract(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        try
        {
            using var document = PdfDocument.Open(pdf);
            var text = new StringBuilder();
            for (var number = 1; number <= Math.Min(document.NumberOfPages, MaxPages) && text.Length < MaxCharacters; number++)
                text.AppendLine(ContentOrderTextExtractor.GetText(document.GetPage(number)));

            var result = text.Length > MaxCharacters ? text.ToString(0, MaxCharacters) : text.ToString();
            return result.Count(char.IsLetter) >= MinLetters ? result.Trim() : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Any parser failure means the same thing to the caller: a person has to read this file.
            return null;
        }
    }
}
