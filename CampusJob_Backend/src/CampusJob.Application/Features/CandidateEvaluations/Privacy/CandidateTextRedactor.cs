using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.CandidateEvaluations.Privacy;

/// <summary>Values the system already knows about the candidate. They must never reach the AI.</summary>
public sealed record CandidateIdentity(
    string? FullName = null,
    string? Username = null,
    string? Email = null,
    string? Phone = null,
    string? Address = null,
    DateOnly? DateOfBirth = null)
{
    public static CandidateIdentity From(JobSeeker? seeker) => new(
        seeker?.User?.FullName, seeker?.User?.Username, seeker?.User?.Email,
        seeker?.User?.PhoneNumber, seeker?.Address, seeker?.User?.DateOfBirth);
}

/// <summary>Removes personal data from free text written by the candidate or the recruiter.</summary>
public static class CandidateTextRedactor
{
    public const string CandidatePlaceholder = "[ỨNG VIÊN]";
    public const string Hidden = "[ĐÃ ẨN]";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private static Regex Pattern(string pattern, RegexOptions options = Options) => new(pattern, options, Timeout);

    internal static readonly Regex EmailPattern = Pattern(@"(?<![a-z0-9._%+\-])[a-z0-9._%+\-]+\s?(?:@|\(at\)|\[at\])\s?[a-z0-9.\-]+\.[a-z]{2,}");

    // Bare host names are only links with a path or a known social host, so "ASP.NET" survives.
    internal static readonly Regex LinkPattern = Pattern(
        @"(?:https?://|www\.)[^\s""'<>\)\]]+" +
        @"|(?<![a-z0-9.\-])(?:[a-z0-9\-]+\.)*(?:facebook|fb|linkedin|github|gitlab|behance|dribbble|instagram|tiktok|zalo|youtube|youtu|t)\.(?:com|me|net|be)/?[^\s""'<>\)\],;]*" +
        @"|(?<![a-z0-9.\-])(?:[a-z0-9\-]+\.)+(?:com|net|org|vn|io|me|dev|app|info|page|site|xyz)/[^\s""'<>\)\],;]+");

    // Vietnamese mobile and landline numbers, or any number written with a country code.
    internal static readonly Regex PhonePattern = Pattern(
        @"(?<![\d/])(?!\d{1,2}[.:h]\d{2}[ \t]*[\-–])(?:\(?\+?84\)?[\s.\-]?|\(?0)(?:[35789]|2\d)\)?(?:[\s.\-]?\d){8}(?![\d/])" +
        @"|\+\d{1,3}(?:[\s.\-]?\d){8,12}(?!\d)");

    internal static readonly Regex CitizenIdPattern = Pattern(@"(?<![\d.,])\d{12}(?![\d.,]?\d)");

    private static readonly Regex StudentIdPattern = Pattern(@"\b[A-Z]{2} ?\d{6}\b", RegexOptions.CultureInvariant);

    // Labels whose value is personal whatever it says. Contact labels are left to the patterns above,
    // because "Mobile: Flutter" is a skill, not a phone number.
    private const string Labels =
        @"họ\s*(?:và\s*)?tên(?:\s*(?:bố|mẹ|cha))?|full\s*name|bố|mẹ|cha|phụ\s*huynh|người\s*yêu|" +
        @"ngày(?:\s*tháng(?:\s*năm)?)?\s*sinh|năm\s*sinh|date\s*of\s*birth|d\.?o\.?b|độ\s*tuổi|tuổi|age|" +
        @"giới\s*tính|gender|sex|địa\s*chỉ(?:\s*(?:nhà|thường\s*trú|tạm\s*trú|hiện\s*tại))?|address|quê\s*quán|nơi\s*ở(?:\s*hiện\s*tại)?|hometown|" +
        @"dân\s*tộc|tôn\s*giáo|tình\s*trạng\s*hôn\s*nhân|marital\s*status|quốc\s*tịch|nationality|" +
        @"số\s*cccd|cccd|cmnd|căn\s*cước(?:\s*công\s*dân)?|mssv|mã\s*(?:số\s*)?sinh\s*viên|student\s*id|" +
        // The same labels typed without accents. Short ones such as "me" are left out: "About me:" is English.
        @"ho\s*(?:va\s*)?ten|ngay\s*sinh|nam\s*sinh|gioi\s*tinh|dia\s*chi|que\s*quan|noi\s*o(?:\s*hien\s*tai)?|" +
        @"dan\s*toc|ton\s*giao|tinh\s*trang\s*hon\s*nhan|quoc\s*tich|can\s*cuoc(?:\s*cong\s*dan)?|ma\s*(?:so\s*)?sinh\s*vien";

    // "Label: value" up to the next separator or the next label on the same line.
    private static readonly Regex LabelledValue = Pattern(
        $@"(?<![\p{{L}}\p{{N}}])(?<label>(?:{Labels})[ \t]*[:：])[ \t]*(?<value>(?:(?![ \t]+(?:{Labels})[ \t]*[:：])[^\r\n|•])+)");

    private static readonly Regex BirthCue = Pattern(
        @"(?<cue>(?<![\p{L}])(?:sinh\s*(?:năm|ngày|nam|ngay)|(?:năm|ngày|nam|ngay)\s*sinh|born\s*(?:in|on))[ \t]*[:\-]?[ \t]*)(?<value>\d{1,2}[\/.\-]\d{1,2}[\/.\-]\d{2,4}|(?:19|20)\d{2})");

    // Two-column CVs often come out with the label on one line and the value on the next.
    private static readonly Regex LabelOnOwnLine = Pattern(
        @"^(?<label>[ \t]*(?:địa\s*chỉ|address|quê\s*quán|hometown|nơi\s*ở|dân\s*tộc|tôn\s*giáo|giới\s*tính|gender|họ\s*(?:và\s*)?tên|" +
        @"dia\s*chi|que\s*quan|noi\s*o|dan\s*toc|ton\s*giao|gioi\s*tinh|ho\s*(?:va\s*)?ten)[ \t]*\r?\n)(?<value>[^\r\n]+)",
        Options | RegexOptions.Multiline);

    private static readonly Regex Hometown = Pattern(
        @"(?<cue>(?<![\p{L}])(?:quê(?:\s*quán)?(?:\s+(?:em|mình|tôi))?|nhà\s+(?:em|mình)|que\s+(?:quan|em|minh|toi))(?:\s+(?:ở|tại|o|tai))?[ \t]+)(?<value>(?-i:\p{Lu}\p{Ll}*)(?:[ \t]+(?-i:\p{Lu}\p{Ll}*))*)");

    private static readonly Regex Ethnicity = Pattern(
        @"(?<cue>(?<![\p{L}])(?:dân\s*tộc|dan\s*toc)[ \t]+)(?-i:Kinh|Tày|Tay|Thái|Thai|Mường|Muong|Khmer|Hoa|Nùng|Nung|H'?Mông|H'?Mong|Dao|Gia ?Rai|Ê ?Đê|E ?De|Chăm|Cham)(?![\p{L}])");

    private static readonly Regex PartyMember = Pattern(@"(?<![\p{L}])đảng\s*viên(?![\p{L}])");

    private static readonly Regex NumberedId = Pattern(
        @"(?<cue>(?<![\p{L}])(?:cccd|cmnd|căn\s*cước(?:\s*công\s*dân)?)(?:[ \t]*số)?[ \t]*[:\-]?[ \t]*)\d{9,12}(?!\d)");

    private static readonly Regex SocialHandle = Pattern(
        @"(?<cue>(?<![\p{L}])(?:facebook|fb|zalo|skype|instagram|telegram)[ \t]*[:：][ \t]*)@?[a-z0-9._\-]{4,}(?=[ \t]*(?:\r?$|\|))",
        Options | RegexOptions.Multiline);

    private static readonly Regex GenderAfterLabel = Pattern(
        @"(?<cue>(?<![\p{L}])(?:giới\s*tính|gioi\s*tinh|gender)[ \t]+)(?:nam|nữ|nu|male|female)(?![\p{L}])");

    // "Nữ - 2004" and "Nam, 21 tuổi" at the start of a line or of a field.
    private static readonly Regex GenderBesideBirth = Pattern(
        @"(?<cue>(?:^|[|•])[ \t]*)(?:nam|nữ|nu|male|female)(?<gap>[ \t]*[,|\-–•][ \t]*)(?:(?<year>(?:19[89]|20[01])\d)(?!\d)|(?=\[ĐÃ ẨN\]))",
        Options | RegexOptions.Multiline);

    // Ages of an adult applicant; children's ages in tutoring experience stay.
    private static readonly Regex AgePattern = Pattern(@"(?<![\d\-–])(?<![\-–]\s)(?:1[7-9]|2\d|3[0-5])[ \t]*(?:tuổi|years?\s*old)");

    private static readonly Regex GenderedStudent = Pattern(@"(?<![\p{L}])(?:nam|nữ|nu)[ \t]+(?=sinh(?![\p{L}])(?![ \t]*(?:năm|ngày|nam|ngay)))");
    private static readonly Regex GenderedStudentEn = Pattern(@"\b(?:fe)?male[ \t]+(?=student\b)");
    private static readonly Regex GenderOnlyLine = Pattern(
        @"^[ \t]*(?:nam|nữ|nu|male|female)[ \t]*(?=\r?$|\|)", Options | RegexOptions.Multiline);

    private static readonly Regex StreetAddress = Pattern(
        @"(?<![\p{L}\p{N}])(?:(?:số|nhà)[ \t]*\d+[\p{L}]?[ \t,]+(?=(?:ngõ|ngách|hẻm|kiệt|đường|phố))[^\r\n|•;]*|(?:\d+[\p{L}]?[ \t,]+)?(?:ngõ|ngách|hẻm|kiệt)[ \t]*\d+[^\r\n|•;]*)");

    // The heading must be alone or followed by a colon, and takes at most six lines with it.
    private static readonly Regex ReferenceSection = Pattern(
        @"^[ \t]*(?:(?:người\s*(?:tham\s*(?:chiếu|khảo)|giới\s*thiệu|liên\s*hệ\s*tham\s*chiếu)|thông\s*tin\s*tham\s*chiếu|tham\s*chiếu|references?)[ \t]*(?:[:：][^\r\n]*)?|tham\s*khảo[ \t]*[:：][^\r\n]*)(?=\r?$)" +
        @"(?:\r?\n(?![ \t]*(?!(?:anh|chị|ông|bà|mr|ms|mrs)\b)(?-i:[^\p{Ll}\r\n]*\p{Lu}[^\p{Ll}\r\n]*\p{Lu}[^\p{Ll}\r\n]*)(?=\r?$))(?![ \t]*(?:ngoại\s*ngữ|tin\s*học|thành\s*tích|thông\s*tin|english|technical|achievements?|kinh\s*nghiệm|học\s*vấn|trình\s*độ|kỹ\s*năng|chứng\s*chỉ|hoạt\s*động|dự\s*án|mục\s*tiêu|giải\s*thưởng|sở\s*thích|education|experience|work|skills?|certificat|projects?|activit|objective|awards?|interests?|languages?|summary)\b)[^\r\n]*){0,6}",
        Options | RegexOptions.Multiline);

    public static string Redact(string? text, CandidateIdentity identity, IDictionary<string, int>? counts = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var result = text.Normalize(NormalizationForm.FormC);
        result = Replace(result, ReferenceSection, _ => Hidden, "reference", counts);
        // Addresses and links go before the name, or masking the name would cut an e-mail address in half.
        result = RedactContacts(result, counts);
        result = RedactName(result, identity, counts);
        result = RedactKnownValues(result, identity, counts);
        result = Replace(result, LabelledValue, HideLabelledValue, "field", counts);
        result = Replace(result, LabelOnOwnLine, m => IsHidden(m.Groups["value"].Value)
            ? m.Value
            : m.Groups["label"].Value + Hidden, "field", counts);
        result = Replace(result, BirthCue, KeepCue, "birth", counts);
        result = Replace(result, Birthplace, KeepCue, "address", counts);
        result = Replace(result, AgePattern, _ => Hidden, "age", counts);
        result = Replace(result, Hometown, KeepCue, "address", counts);
        result = Replace(result, Ethnicity, KeepCue, "field", counts);
        result = Replace(result, PartyMember, _ => Hidden, "field", counts);
        result = Replace(result, NumberedId, KeepCue, "id", counts);
        result = Replace(result, SocialHandle, KeepCue, "link", counts);
        result = Replace(result, GenderAfterLabel, KeepCue, "gender", counts);
        result = Replace(result, GenderOfSelf, KeepCue, "gender", counts);
        result = Replace(result, MaritalStatus, _ => Hidden, "field", counts);
        result = Replace(result, GenderBesideBirth,
            m => m.Groups["cue"].Value + Hidden + m.Groups["gap"].Value + (m.Groups["year"].Success ? Hidden : string.Empty),
            "gender", counts);
        result = Replace(result, GenderedStudent, _ => string.Empty, "gender", counts);
        result = Replace(result, GenderedStudentEn, _ => string.Empty, "gender", counts);
        result = Replace(result, GenderOnlyLine, _ => Hidden, "gender", counts);
        result = Replace(result, StreetAddress, _ => Hidden, "address", counts);
        result = Replace(result, StudentIdPattern, _ => Hidden, "id", counts);
        return result.Trim();
    }

    private static readonly Regex ShortLabel = Pattern(
        @"^(?:bố|mẹ|cha|phụ|người|tuổi|độ|age|giới|gender|sex|dân|tôn|tình|marital|quốc|nationality|gioi|dan|ton|tinh|quoc)");

    private static readonly Regex IdLabel = Pattern(@"^(?:số|mssv|mã|ma\s|student|cccd|cmnd|căn|can\s)");

    // Only the number itself, so what shares its line ("… MSSV: SE1701. GPA 3.4") is kept.
    // Letters and digits mix freely in student numbers ("B21DCCN123", "20T1020123"). No digit: hide the whole value.
    private static readonly Regex IdValue = Pattern(@"^(?:\p{L}{1,4}[ \-])?(?=\p{L}*\d)[\p{L}\d]+(?:[.\-/][\p{L}\d]+| \d[\p{L}\d]*)*");

    private static readonly Regex Birthplace = Pattern(
        @"(?<cue>(?<![\p{L}])(?:sinh\s*(?:ngày|năm|ngay|nam)|(?:ngày|ngay)\s*sinh|born)[^\r\n|•]{0,20}?\[ĐÃ ẨN\],?[ \t]+(?:tại|tai|in|at)[ \t]+)" +
        @"(?<value>(?-i:\p{Lu}\p{Ll}*)(?:[ \t]+(?-i:\p{Lu}\p{Ll}*))*)");

    /// <summary>Addresses run over commas; a name, age or gender does not, and what follows is kept.</summary>
    private static string HideLabelledValue(Match match)
    {
        var label = match.Groups["label"].Value;
        var value = match.Groups["value"].Value;
        var rest = string.Empty;
        var comma = ShortLabel.IsMatch(label) ? value.IndexOfAny([',', ';']) : -1;
        if (comma >= 0)
            (value, rest) = (value[..comma], value[comma..]);
        else if (IdLabel.IsMatch(label) && IdValue.Match(value) is { Success: true } id)
            (value, rest) = (id.Value, value[id.Length..]);
        return IsHidden(value) ? match.Value : $"{label} {Hidden}{rest}";
    }

    private static readonly Regex GenderOfSelf = Pattern(
        @"(?<cue>(?<![\p{L}])(?:em|mình|tôi|minh|toi)\s+(?:là|la)\s+(?:(?:một|mot)\s+)?)(?:nữ|nam|nu)(?![\p{L}])(?=[ \t]*(?:[,.;]|\r?$))",
        Options | RegexOptions.Multiline);

    private static readonly Regex MaritalStatus = Pattern(
        @"(?<![\p{L}])(?:độc\s*thân|(?:đã|chưa)\s+(?:kết\s*hôn|lập\s*gia\s*đình)|doc\s*than|(?:da|chua)\s+(?:ket\s*hon|lap\s*gia\s*dinh))(?![\p{L}])");

    private static string KeepCue(Match match) => match.Groups["cue"].Value + Hidden;

    /// <summary>Contact details only, for job posting text where candidate rules would remove real requirements.</summary>
    public static string RedactContacts(string? text, IDictionary<string, int>? counts = null)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var result = text.Normalize(NormalizationForm.FormC);
        result = Replace(result, EmailPattern, _ => Hidden, "email", counts);
        result = Replace(result, LinkPattern, _ => Hidden, "link", counts);
        result = Replace(result, PhonePattern, _ => Hidden, "phone", counts);
        result = Replace(result, CitizenIdPattern, _ => Hidden, "id", counts);
        return result;
    }

    /// <summary>Lower-cases nothing but removes Vietnamese accents, keeping one output char per input char.</summary>
    internal static string Fold(string text)
    {
        var folded = new char[text.Length];
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            folded[i] = c switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                < '\u0080' => c,
                _ when char.IsSurrogate(c) => c,
                _ => c.ToString().Normalize(NormalizationForm.FormD)[0]
            };
        }
        return new string(folded);
    }

    internal static string[] NameParts(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName)
            ? []
            : fullName.Normalize(NormalizationForm.FormC)
                .Split([' ', '\t', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries)
                .Where(part => part.All(char.IsLetter))
                .ToArray();

    private static string RedactName(string text, CandidateIdentity identity, IDictionary<string, int>? counts)
    {
        var parts = NameParts(identity.FullName);
        if (parts.Length == 0)
            return text;

        var folded = parts.Select(Fold).ToArray();
        var given = folded[^1];
        if (parts.Length >= 2)
        {
            var family = folded[0];
            string[][] variants =
            [
                folded,
                [given, .. folded[..^1]],
                [given, family],
                [family, given]
            ];
            foreach (var variant in variants.OrderByDescending(v => v.Sum(p => p.Length)))
                text = ReplaceFolded(text, Word(string.Join(@"[\s._\-]*", variant.Select(Regex.Escape))),
                    Options, CandidatePlaceholder, "name", counts, parts);

            // "Nguyễn V. Minh", "N.V. Minh", "Minh N.V". An initial needs a dot or a space after it.
            var shortened = string.Concat(folded[..^1].Select(part =>
                $@"(?:{Regex.Escape(part)}[\s._\-]*|{part[0]}(?:\.\s*|\s+))"));
            text = ReplaceFolded(text, Word(shortened + Regex.Escape(given)), Options, CandidatePlaceholder, "name", counts, parts);
            var trailing = string.Concat(folded[..^1].Select((part, i) => (i == 0 ? "" : @"\s*") + part[0] + @"\."));
            text = ReplaceFolded(text, $@"(?<![\p{{L}}]){Regex.Escape(given)}[ \t]+{trailing[..^2]}(?![\p{{L}}])", Options,
                CandidatePlaceholder, "name", counts, parts);

            // Initials plus given name, the usual shape of a user name or e-mail alias.
            var alias = string.Concat(folded[..^1].Select(part => part[0])) + given;
            if (alias.Length >= 4)
                text = ReplaceFolded(text, Word(Regex.Escape(alias)), Options, CandidatePlaceholder, "name", counts, parts);
        }

        if (parts.Length >= 3)
        {
            // "Văn Minh" is also an ordinary phrase, so only the capitalised name is removed.
            var middle = new[] { parts[^2], parts[^1] };
            var shapes = new[]
            {
                string.Join(' ', middle.Select(Capitalise)),
                string.Join(' ', middle).ToUpper(CultureInfo.InvariantCulture),
                string.Join(' ', middle.Select(p => Capitalise(Fold(p)))),
                string.Join(' ', middle.Select(Fold)).ToUpper(CultureInfo.InvariantCulture)
            };
            foreach (var shape in shapes.Distinct())
                text = Replace(text, Pattern(Word(Regex.Escape(shape)), RegexOptions.CultureInvariant),
                    _ => CandidatePlaceholder, "name", counts);
        }

        // A given name on its own is often a normal word ("thông minh"), so it needs an introduction before it.
        var cue = @"(?<=(?<![\p{L}])(?:em\s+là|mình\s+là|tôi\s+là|em\s+tên(?:\s+là)?|mình\s+tên(?:\s+là)?|tên(?:\s+của)?\s+(?:em|mình|tôi)\s+là|" +
                  @"tên\s+là|i\s+am|i'm|my\s+name\s+is|trân\s+trọng[,.]?|thân\s+mến[,.]?|best\s+regards[,.]?|sincerely[,.]?)\s{1,3})";
        var introduced = Pattern(cue + Word(Regex.Escape(parts[^1])));
        text = Replace(text, introduced, _ => CandidatePlaceholder, "name", counts);
        if (given != parts[^1])
            text = Replace(text, Pattern(cue + Word(Regex.Escape(given))), _ => CandidatePlaceholder, "name", counts);

        // A signature line, or the name opening a sentence about oneself.
        var own = $"(?:{Regex.Escape(parts[^1])}|{Regex.Escape(given)})";
        text = Replace(text, Pattern($@"(?<=^[ \t]*){own}(?=[ \t]*\.?[ \t]*\r?$)", Options | RegexOptions.Multiline),
            _ => CandidatePlaceholder, "name", counts);
        var opening = string.Join('|', new[] { parts[^1], Fold(parts[^1]) }.Select(n => Regex.Escape(Capitalise(n))).Distinct());
        text = Replace(text, Pattern(
                $@"(?<=(?:^|[.!?])[ \t]*)(?:{opening})(?=[ \t]+(?i:rất\s+mong|xin|mong\s+(?:muốn|được)|cảm\s+ơn)(?![\p{{L}}]))",
                RegexOptions.CultureInvariant | RegexOptions.Multiline),
            _ => CandidatePlaceholder, "name", counts);
        return text;
    }

    /// <summary>
    /// Whether an accent-free match really is the name. Words written with other accents are other words
    /// ("đồ ăn" is not "Đỗ An"), and for a two-word name lower-case unaccented text is left alone.
    /// </summary>
    internal static bool LooksLikeName(string span, string[] nameParts)
    {
        var words = Regex.Split(span, @"[^\p{L}]+", RegexOptions.None, Timeout).Where(word => word.Length > 0).ToArray();
        if (nameParts.Length == 2 && words.All(word => Fold(word) == word && word.All(char.IsLower)))
            return false;

        return words.All(word =>
            Fold(word) == word ||
            word.Length == 1 && nameParts.Any(part => char.ToLowerInvariant(part[0]) == char.ToLowerInvariant(word[0])) ||
            nameParts.Any(part => AccentKey(part) == AccentKey(word)));
    }

    // Base letters plus the accents in any order, so "Hoà" and "Hòa" are the same word.
    private static string AccentKey(string word)
    {
        var decomposed = word.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return Fold(word).ToLowerInvariant() + "|" + new string(decomposed
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark).Order().ToArray());
    }

    private static string RedactKnownValues(string text, CandidateIdentity identity, IDictionary<string, int>? counts)
    {
        if (identity.Username is { Length: >= 4 } username && IsDistinctive(username, identity))
            text = Replace(text, Pattern(Word(Regex.Escape(username))), _ => Hidden, "username", counts);

        var alias = identity.Email?.Split('@')[0];
        if (alias is { Length: >= 5 } && IsDistinctive(alias, identity))
            text = Replace(text, Pattern(Word(Regex.Escape(alias)) + @"(?!\s?@)"), _ => Hidden, "username", counts);

        var digits = new string((identity.Phone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length >= 9)
        {
            var local = digits[^9..];
            text = Replace(text, Pattern(@"(?<!\d)(?:\+?84|0)?[\s.\-()]*" + string.Join(@"[\s.\-()]*", local.ToCharArray()) + @"(?!\d)"),
                _ => Hidden, "phone", counts);
        }

        if (identity.DateOfBirth is { } dob)
        {
            var (d, m, y) = (dob.Day, dob.Month, dob.Year);
            var month = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m);
            text = Replace(text, Pattern(
                $@"(?<!\d)(?:0?{d}\s*[\/.\-]\s*0?{m}\s*[\/.\-]\s*(?:{y}|{y % 100:00})|{y}-0?{m}-0?{d}|0?{d}\s+tháng\s+0?{m}\s+năm\s+{y}|0?{d}(?:st|nd|rd|th)?\s+{month[..3]}\p{{L}}*,?\s+{y}|{month[..3]}\p{{L}}*\.?\s+0?{d}(?:st|nd|rd|th)?,?\s+{y})(?!\d)"),
                _ => Hidden, "birth", counts);
            // The birth year on its own ("Hà Nội, 2004") has no other meaning on a student's CV.
            text = Replace(text, Pattern($@"(?<![\d.,/\-]){y}(?!\d|[.,/\-]\d)"), _ => Hidden, "birth", counts);
        }

        foreach (var segment in AddressSegments(identity.Address))
            // A ward often shares its name with a school ("Bách Khoa"); the school name is not an address.
            text = ReplaceFolded(text, NotAfterSchoolWord + Word(Regex.Escape(Fold(segment)).Replace(@"\ ", @"\s+")),
                Options, Hidden, "address", counts);

        return text;
    }

    private const string NotAfterSchoolWord =
        @"(?<!(?<![\p{L}])(?:dai\s*hoc|dh|truong|cao\s*dang|hoc\s*vien|thpt|thcs)\s+)";

    private static readonly string[] BroadPlaces = ["ha noi", "ho chi minh", "tp ho chi minh", "tp.hcm", "da nang", "hai phong", "can tho", "viet nam"];

    private const string PlacePrefix =
        @"^(?:(?:(?:số|nhà)\s*\d+\p{L}?|(?:ngõ|ngách|hẻm|kiệt)\s*[\d/]+|đường|phố|thôn|xóm|ấp|tổ|phường|xã|thị\s*trấn|quận|huyện|thành\s*phố|tỉnh|p\.|q\.|tp\.?)[\s,]*)+";

    private static bool IsDistinctive(string handle, CandidateIdentity identity)
    {
        var parts = NameParts(identity.FullName);
        return handle.Any(c => char.IsDigit(c) || c is '.' or '_' or '-') ||
               parts.Length > 0 && Fold(handle).Contains(Fold(parts[^1]), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The whole address, each part of it, and the bare place names ("Dịch Vọng" for "Phường Dịch Vọng").
    /// City and province names are left alone.
    /// </summary>
    private static IEnumerable<string> AddressSegments(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            yield break;

        var normalized = address.Trim().Normalize(NormalizationForm.FormC);
        if (normalized.Contains(',') || normalized.Any(char.IsDigit))
            yield return normalized;

        var segments = normalized.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var name = Regex.Replace(segment, PlacePrefix, string.Empty, Options, Timeout).Trim();
            var specific = name != segment || segment.Any(char.IsDigit) || (segments.Length > 1 && i < segments.Length - 1);
            if (!specific || BroadPlaces.Contains(Fold(name).ToLowerInvariant()))
                continue;

            if (segment.Length >= 4 && segment != normalized)
                yield return segment;
            if (name.Length >= 4 && name != segment && name.Any(char.IsLetter))
                yield return name;
        }
    }

    private static string Capitalise(string word) =>
        char.ToUpper(word[0], CultureInfo.InvariantCulture) + word[1..].ToLower(CultureInfo.InvariantCulture);

    private static string Word(string body) => $@"(?<![\p{{L}}\p{{N}}])(?:{body})(?![\p{{L}}\p{{N}}])";

    private static bool IsHidden(string value) => value.Trim() is Hidden or CandidatePlaceholder;

    private static string Replace(string text, Regex pattern, MatchEvaluator replacement, string kind,
        IDictionary<string, int>? counts) =>
        pattern.Replace(text, match =>
        {
            var value = replacement(match);
            if (value != match.Value)
                Count(counts, kind);
            return value;
        });

    /// <summary>Matches against the accent-free text and cuts the same span out of the original.</summary>
    private static string ReplaceFolded(string text, string pattern, RegexOptions options, string replacement,
        string kind, IDictionary<string, int>? counts, string[]? nameParts = null)
    {
        var matches = Regex.Matches(Fold(text), pattern, options, Timeout)
            .Where(match => nameParts is null || LooksLikeName(text.Substring(match.Index, match.Length), nameParts))
            .ToList();
        if (matches.Count == 0)
            return text;

        var builder = new StringBuilder(text);
        for (var i = matches.Count - 1; i >= 0; i--)
        {
            builder.Remove(matches[i].Index, matches[i].Length).Insert(matches[i].Index, replacement);
            Count(counts, kind);
        }
        return builder.ToString();
    }

    private static void Count(IDictionary<string, int>? counts, string kind)
    {
        if (counts is not null)
            counts[kind] = counts.TryGetValue(kind, out var current) ? current + 1 : 1;
    }
}
