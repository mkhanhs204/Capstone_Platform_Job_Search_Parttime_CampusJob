using System.Text.RegularExpressions;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Rules;

public static partial class RecruiterVerificationRules
{
    private static readonly HashSet<string> FreeEmailDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "gmail.com", "yahoo.com", "yahoo.com.vn", "hotmail.com", "outlook.com", "live.com", "icloud.com", "zoho.com", "proton.me", "protonmail.com"
    };

    public static bool TryParseEmployerType(string? raw, out RecruiterEmployerType type)
    {
        switch ((raw ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "INDIVIDUAL":
                type = RecruiterEmployerType.Individual;
                return true;
            case "HOUSEHOLD_STORE":
            case "STORE":
                type = RecruiterEmployerType.HouseholdStore;
                return true;
            case "ENTERPRISE":
                type = RecruiterEmployerType.Enterprise;
                return true;
            default:
                type = default;
                return false;
        }
    }

    public static string? ToEmployerTypeCode(RecruiterEmployerType? type) => type switch
    {
        RecruiterEmployerType.Individual => "INDIVIDUAL",
        RecruiterEmployerType.HouseholdStore => "HOUSEHOLD_STORE",
        RecruiterEmployerType.Enterprise => "ENTERPRISE",
        _ => null
    };

    public static string ToStatusCode(RecruiterVerificationStatus status) => status switch
    {
        RecruiterVerificationStatus.PendingReview => "PENDING_REVIEW",
        RecruiterVerificationStatus.Verified => "VERIFIED",
        RecruiterVerificationStatus.ChangesRequested => "CHANGES_REQUESTED",
        RecruiterVerificationStatus.Rejected => "REJECTED",
        RecruiterVerificationStatus.Revoked => "REVOKED",
        _ => "UNVERIFIED"
    };

    public static string ToDocumentTypeCode(RecruiterVerificationDocumentType docType) => docType switch
    {
        RecruiterVerificationDocumentType.BusinessLicense => "BUSINESS_LICENSE",
        RecruiterVerificationDocumentType.StorefrontPhoto => "STOREFRONT_PHOTO",
        RecruiterVerificationDocumentType.AuthorizationLetter => "AUTHORIZATION_LETTER",
        RecruiterVerificationDocumentType.RepresentativeIdCard => "REPRESENTATIVE_ID_CARD",
        _ => "OTHER_PROOF"
    };

    public static string? GetBadgeLabel(bool isVerified, RecruiterEmployerType? verifiedEmployerType)
    {
        if (!isVerified) return null;

        return verifiedEmployerType switch
        {
            RecruiterEmployerType.Individual => "Cá nhân đã xác minh",
            RecruiterEmployerType.HouseholdStore => "Cửa hàng / Hộ kinh doanh đã xác minh",
            RecruiterEmployerType.Enterprise => "Doanh nghiệp đã xác minh",
            _ => "Đã xác minh"
        };
    }

    public static string NormalizeTaxCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return Regex.Replace(raw.Trim(), @"\s+", "");
    }

    public static bool IsValidVietnameseTaxCode(string? taxCode)
    {
        var normalized = NormalizeTaxCode(taxCode);
        return !string.IsNullOrEmpty(normalized) && TaxCodeRegex().IsMatch(normalized);
    }

    public static string NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return Regex.Replace(raw.Trim(), @"[\s\.\-\(\)]+", "");
    }

    public static bool IsValidVietnamesePhone(string? phone)
    {
        var normalized = NormalizePhone(phone);
        return !string.IsNullOrEmpty(normalized) && PhoneRegex().IsMatch(normalized);
    }

    public static bool IsValidHttpUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host);
    }

    public static bool IsValidEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        var at = trimmed.IndexOf('@');
        if (at <= 0 || at != trimmed.LastIndexOf('@') || at >= trimmed.Length - 1) return false;
        var domain = trimmed[(at + 1)..];
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.') && !trimmed.Any(char.IsWhiteSpace);
    }

    public static bool IsFreeWebmailDomain(string? email)
    {
        if (!IsValidEmail(email)) return true;
        var domain = email!.Trim().Split('@')[1];
        return FreeEmailDomains.Contains(domain);
    }

    public static bool IsSamePersonName(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        var normA = Regex.Replace(a.Trim(), @"\s+", " ");
        var normB = Regex.Replace(b.Trim(), @"\s+", " ");
        return string.Equals(normA, normB, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^\d{10}(-\d{3})?$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxCodeRegex();

    [GeneratedRegex(@"^(\+84|84|0)\d{8,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneRegex();
}
