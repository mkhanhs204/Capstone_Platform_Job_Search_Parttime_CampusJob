using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Application.Features.CandidateEvaluations.Privacy;

/// <summary>
/// Last check before anything leaves the system. It does not reuse the redactor's replacements, so a gap there
/// stops the call instead of leaking.
/// </summary>
public static class AiPayloadPrivacyGuard
{
    /// <summary>Kinds of personal data still present. Never returns the data itself.</summary>
    public static IReadOnlyList<string> FindLeaks(CandidateEvaluationInput input, CandidateIdentity identity)
    {
        var candidateText = input.TextSources.Select(source => source.Text).ToArray();
        var jobText = new[] { input.JobTitle, input.JobDescription }
            .Concat(input.Criteria.SelectMany(criterion => new[] { criterion.Name, criterion.Value }));

        var leaks = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var text in candidateText.Concat(jobText).Where(text => !string.IsNullOrEmpty(text)))
        {
            if (CandidateTextRedactor.EmailPattern.IsMatch(text)) leaks.Add("email");
            if (CandidateTextRedactor.LinkPattern.IsMatch(text)) leaks.Add("link");
            if (CandidateTextRedactor.PhonePattern.IsMatch(text)) leaks.Add("phone");
            if (CandidateTextRedactor.CitizenIdPattern.IsMatch(text)) leaks.Add("id");
        }

        // Whole words only: a short name such as "Lê An" must not match inside "clean".
        var nameParts = CandidateTextRedactor.NameParts(identity.FullName);
        var name = nameParts.Length >= 2
            ? new Regex(@"(?<!\p{L})" + string.Join(@"[^\p{L}\p{N}]*", nameParts.Select(part => Regex.Escape(CandidateTextRedactor.Fold(part)))) + @"(?!\p{L})",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2))
            : null;
        var email = identity.Email?.Trim();
        var phone = Digits(identity.Phone);
        var address = identity.Address is { Length: >= 12 } ? Squash(identity.Address) : string.Empty;

        foreach (var text in candidateText)
        {
            var composed = text.Normalize();
            if (name is not null && name.Matches(CandidateTextRedactor.Fold(composed))
                    .Any(match => CandidateTextRedactor.LooksLikeName(composed.Substring(match.Index, match.Length), nameParts)))
                leaks.Add("name");
            if (identity.DateOfBirth is { } dob && Regex.Matches(text, @"(?<!\d)(\d{1,2})\D{1,3}(\d{1,2})\D{1,3}(\d{4})(?!\d)", RegexOptions.None, TimeSpan.FromSeconds(2))
                    .Any(match => int.Parse(match.Groups[3].Value) == dob.Year &&
                        (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)) is var pair &&
                        (pair == (dob.Day, dob.Month) || pair == (dob.Month, dob.Day))))
                leaks.Add("birth");
            if (address.Length > 0 && Squash(text).Contains(address, StringComparison.Ordinal)) leaks.Add("address");
            if (!string.IsNullOrEmpty(email) && text.Contains(email, StringComparison.OrdinalIgnoreCase)) leaks.Add("email");
            if (phone.Length >= 9 && Regex.Matches(text, @"\d(?:[\s.\-()]{0,2}\d)+", RegexOptions.None, TimeSpan.FromSeconds(2))
                    .Any(match => Digits(match.Value).Contains(phone[^9..], StringComparison.Ordinal)))
                leaks.Add("phone");
        }

        return leaks.ToArray();
    }

    private static string Digits(string? value) => new((value ?? string.Empty).Where(char.IsDigit).ToArray());

    private static string Squash(string value) =>
        new(CandidateTextRedactor.Fold(value.Normalize()).Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant).ToArray());
}
