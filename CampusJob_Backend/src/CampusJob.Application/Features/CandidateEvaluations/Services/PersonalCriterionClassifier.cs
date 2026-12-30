using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.CandidateEvaluations.Services;

public enum CriterionEvaluator
{
    /// <summary>Sent to the AI with the anonymised profile.</summary>
    Ai,
    /// <summary>Checked by this system against data that never leaves it.</summary>
    System,
    /// <summary>Not scored; the recruiter looks at it.</summary>
    Recruiter
}

public enum PersonalCriterionKind { None, Gender, Age, Area, NoShow, CompletedJobs, PrivateLife }

/// <param name="Minimum">Lowest age or birth year, or the number of completed jobs.</param>
/// <param name="Maximum">Highest age or birth year, or the number of missed shifts allowed.</param>
public sealed record CriterionPlan(
    CriterionEvaluator Evaluator,
    PersonalCriterionKind Kind = PersonalCriterionKind.None,
    int? Minimum = null,
    int? Maximum = null,
    bool ByBirthYear = false,
    IReadOnlyList<string>? Places = null);

/// <summary>Decides who judges a criterion, because the AI is given no personal data.</summary>
public static class PersonalCriterionClassifier
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    private static readonly CriterionPlan Ai = new(CriterionEvaluator.Ai);

    private static Regex Pattern(string pattern) => new(pattern, Options, Timeout);

    // Vietnamese accents matter here: "năm" (year) is not "nam" (male), and "Nam Từ Liêm" is a district.
    private const string Gender = @"(?:nữ|nam(?!\s*châm))(?![\p{L}])(?![ \t]+(?-i:\p{Lu}))(?!\s+sinh\s+(?:lớp|cấp))";

    private static readonly Regex[] GenderPatterns =
    [
        Pattern(@"(?<![\p{L}])giới\s*tính(?![\p{L}])|\b(?:gender|male|female)\b"),
        Pattern(@"^\s*(?:nữ|nam)(?:\s*(?:/|hoặc|hay)\s*(?:nữ|nam))?\s*(?:$|[,;(.]|\s[\-–]\s)"),
        Pattern(@"(?<![\p{L}])(?:ưu\s*tiên|yêu\s*cầu|chỉ\s*(?:tuyển|nhận)|tuyển|cần|là|bạn|ứng\s*viên|nhân\s*viên|sinh\s*viên|giới)\s+" + Gender),
        Pattern(@"(?<![\p{L}])(?:nữ|nam)\s+(?:giới(?![\p{L}])|sinh\s*viên|sinh(?![\p{L}])(?!\s*(?:năm|hoạt|thái|lớp|cấp))|nhân\s*viên)"),
        // "Nữ 18-25", "Tuyển 2 nam", "sinh viên (nữ)", "cao trên 1m60, nữ", "Con gái"
        Pattern(@"^(?:nữ|nam)\s+(?=\d)|(?<![\p{L}])(?:tuyển|nhận)\s+\d+\s*(?:bạn\s*)?" + Gender),
        // "Bán giày nam, nữ" is about the goods, so a list of both does not count here.
        Pattern(@"\(\s*(?:nữ|nam)\s*\)|(?<!(?<![\p{L}])(?:nữ|nam)\s*)[,;]\s*(?:nữ|nam)$|^(?:là\s*)?con\s*(?:gái|trai)$")
    ];

    // Marriage, ethnicity, religion, hometown and party membership are masked before the AI sees the profile.
    // Only the whole name counts: "Múa dân tộc" is a skill.
    private static readonly Regex PrivateLifeName = Pattern(
        @"^(?:(?:tình\s*trạng\s*)?hôn\s*nhân|dân\s*tộc|tôn\s*giáo|quê(?:\s*(?:quán|hương))?|nguyên\s*quán|đảng\s*viên)$");
    private static readonly Regex PrivateLifeValue = Pattern(
        @"(?<![\p{L}])(?:độc\s*thân|(?:chưa|đã)\s*(?:kết\s*hôn|lập\s*gia\s*đình|có\s*gia\s*đình)|không\s*theo\s*đạo)(?![\p{L}])" +
        @"|^(?:ưu\s*tiên\s*)?(?:là\s*)?(?:đảng\s*viên$|người\s*dân\s*tộc(?![\p{L}])|(?:người\s*)?(?:có\s*)?quê\s*(?:quán\s*)?(?:ở|tại|gốc)\s)");

    private const string Range = @"\s*(?:-|–|—|đến|tới)\s*";

    private static readonly Regex BirthRange = Pattern($@"sinh\s*(?:năm|từ(?:\s*năm)?)\s*(\d{{4}}){Range}(?:năm\s*)?(\d{{4}})");
    private static readonly Regex BirthBefore = Pattern(@"sinh\s*(?:từ\s*)?(?:năm\s*)?(\d{4})\s*trở\s*về\s*trước");
    private static readonly Regex BirthAfter = Pattern(@"sinh\s*(?:từ\s*)?(?:năm\s*)?(\d{4})\s*(?:trở\s*(?:về\s*sau|lại(?:\s*đây)?|đi))");
    private static readonly Regex BirthYear = Pattern(@"sinh\s*năm\s*(\d{4})");
    private static readonly Regex AgeRange = Pattern($@"(?:từ\s*)?(\d{{2}}){Range}(\d{{2}})\s*tuổi");
    private static readonly Regex AgeFrom = Pattern(@"(?:(?:từ|trên|đủ|ít\s*nhất|tối\s*thiểu)\s*(\d{2})\s*tuổi(?:\s*trở\s*lên)?|(\d{2})\s*(?:tuổi\s*(?:trở\s*lên|\+)|\+\s*tuổi))");
    private static readonly Regex AgeBelow = Pattern(@"(?:(dưới)|không\s*quá|tối\s*đa)\s*(\d{2})\s*tuổi");
    private static readonly Regex BareRange = Pattern($@"^(?:từ\s*)?(\d{{2}}){Range}(\d{{2}})$");
    private static readonly Regex BareFrom = Pattern(@"^(?:(?:từ|trên|đủ)\s*)?(\d{2})(?:\s*(?:trở\s*lên|\+))?$");

    private static readonly Regex AgeFiller = Pattern(
        @"(?<![\p{L}])(?:độ|tuổi|yêu|cầu|ứng|viên|sinh|là|từ|trong|khoảng|ưu|tiên|nhận|tuyển|các|bạn|người|có)(?![\p{L}])|[^\p{L}\p{N}]+");

    private static readonly Regex Confirmation = Pattern(@"^(?:|có|bắt\s*buộc|đồng\s*ý|yêu\s*cầu)$");
    private static readonly Regex YearRange = Pattern($@"^(\d{{4}}){Range}(\d{{4}})$");

    private static readonly Regex OtherPeoplesAge = Pattern(@"(?<![\p{L}])(?:học\s*sinh|bé|trẻ|con)(?![\p{L}])");

    private static readonly Regex ResidencePhrase = Pattern(
        // A preposition or a place must follow: "Sống tích cực" and "Ở mức B1" are not about where someone lives.
        @"^(?:ưu\s*tiên\s*)?(?:(?:đang|hiện)\s*)?(?:(?:sinh\s*sống|sống|cư\s*trú|nhà(?:\s*ở)?|ở)\s+(?:(?:tại|ở|gần|quanh|khu\s*vực)\s+)+|(?:sinh\s*sống|sống|cư\s*trú|ở)\s+(?=(?-i:\p{Lu})|(?:quận|phường|huyện)\s))");

    private static readonly Regex NoShow = Pattern(
        @"^(?:(?:ứng\s*viên|sinh\s*viên|yêu\s*cầu)\s*)?(?:(?:không|chưa)(?:\s*(?:từng|bao\s*giờ))?(?:\s*bị)?\s*(?:vắng(?:\s*mặt)?|bỏ)(?:\s*ca(?:\s*làm)?)?(?:\s*lần\s*nào)?" +
        @"|(?:vắng(?:\s*mặt)?(?:\s*ca)?|no[\s\-]?show)\s*(?:không\s*quá|tối\s*đa|dưới)\s*(?<max>\d{1,2})\s*(?:lần|ca))$");

    private static readonly Regex CompletedJobs = Pattern(
        @"^(?:(?:ứng\s*viên|sinh\s*viên|yêu\s*cầu)\s*)?(?:(?:đã\s*(?:(?:làm|hoàn\s*thành)\s*)?)|hoàn\s*thành\s*)(?:(?:từ|ít\s*nhất|tối\s*thiểu|trên)\s*)?(?<min>\d{1,3})\s*(?:công\s*)?việc" +
        @"(?:\s*(?:trở\s*lên|đã\s*hoàn\s*thành))?(?:\s*trên\s*campusjob)?$");

    public static CriterionPlan Classify(JobCandidateCriterion criterion) =>
        Classify(criterion.CriterionName, criterion.CriterionValue);

    public static CriterionPlan Classify(string? criterionName, string? criterionValue)
    {
        var name = Clean(criterionName);
        var value = Clean(criterionValue);
        try
        {
            if (GenderPatterns.Any(pattern => pattern.IsMatch(name) || pattern.IsMatch(value)))
                return new(CriterionEvaluator.Recruiter, PersonalCriterionKind.Gender);

            if (PrivateLifeName.IsMatch(name) || PrivateLifeValue.IsMatch(value))
                return new(CriterionEvaluator.Recruiter, PersonalCriterionKind.PrivateLife);

            return ClassifyAge(name, value) ?? ClassifyArea(name, value) ?? ClassifyReputation(name, value) ?? Ai;
        }
        catch (RegexMatchTimeoutException)
        {
            return new(CriterionEvaluator.Recruiter);
        }
    }

    private static CriterionPlan? ClassifyAge(string name, string value)
    {
        var ageName = Regex.IsMatch(name, @"(?<![\p{L}])tuổi(?![\p{L}])(?!\s*nghề)|năm\s*sinh", Options, Timeout);
        // "Đủ 18 tuổi: Bắt buộc" states the requirement in the name.
        var text = Confirmation.IsMatch(value) ? name : value;
        Match match;
        CriterionPlan? plan = null;

        CriterionPlan Years(int? min, int? max) => new(CriterionEvaluator.System, PersonalCriterionKind.Age, min, max, true);
        CriterionPlan Ages(int? min, int? max) => new(CriterionEvaluator.System, PersonalCriterionKind.Age, min, max);
        int Number(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);

        if ((match = BirthRange.Match(text)).Success) plan = Years(Number(match.Groups[1]), Number(match.Groups[2]));
        else if ((match = BirthBefore.Match(text)).Success) plan = Years(null, Number(match.Groups[1]));
        else if ((match = BirthAfter.Match(text)).Success) plan = Years(Number(match.Groups[1]), null);
        else if ((match = BirthYear.Match(text)).Success) plan = Years(Number(match.Groups[1]), Number(match.Groups[1]));
        else if ((match = AgeRange.Match(text)).Success) plan = Ages(Number(match.Groups[1]), Number(match.Groups[2]));
        else if ((match = AgeBelow.Match(text)).Success)
            plan = Ages(null, Number(match.Groups[2]) - (match.Groups[1].Success ? 1 : 0));
        else if ((match = AgeFrom.Match(text)).Success)
            plan = Ages(Number(match.Groups[1].Success ? match.Groups[1] : match.Groups[2]), null);
        else if (ageName && (match = YearRange.Match(text)).Success) plan = Years(Number(match.Groups[1]), Number(match.Groups[2]));
        else if (ageName)
        {
            text = Regex.Replace(text, @"^(?:độ\s*)?tuổi\s*", string.Empty, Options, Timeout);
            if ((match = BareRange.Match(text)).Success) plan = Ages(Number(match.Groups[1]), Number(match.Groups[2]));
            else if ((match = BareFrom.Match(text)).Success) plan = Ages(Number(match.Groups[1]), null);
        }

        if (plan is null)
            return ageName ? new(CriterionEvaluator.Recruiter, PersonalCriterionKind.Age) : null;

        // "Trông trẻ từ 2 tuổi" is about the children, not the applicant.
        if (!ageName && OtherPeoplesAge.IsMatch(text))
            return null;

        // "25-18 tuổi" is a typing mistake; applying it would fail every applicant.
        var rest = text.Remove(match.Index, match.Length);
        return !(plan.Minimum > plan.Maximum) && AgeFiller.Replace(rest, string.Empty).Length == 0
            ? plan
            : new(CriterionEvaluator.Recruiter, PersonalCriterionKind.Age);
    }

    private static CriterionPlan? ClassifyArea(string name, string value)
    {
        var areaName = Regex.IsMatch(name, @"^(?:khu\s*vực(?:\s*(?:sinh\s*sống|sống|ở|cư\s*trú))?|nơi\s*ở(?:\s*hiện\s*tại)?|chỗ\s*ở(?:\s*hiện\s*tại)?|nơi\s*cư\s*trú|địa\s*chỉ(?:\s*(?:nhà|thường\s*trú|tạm\s*trú|hiện\s*tại|nơi\s*ở))?)$", Options, Timeout);
        // "Kỹ năng: Ở Excel mức khá" or "Kinh nghiệm: Ở Highlands Coffee" is not where someone lives.
        var aboutWork = Regex.IsMatch(name, @"kinh\s*nghiệm|kỹ\s*năng", Options, Timeout);
        var phrase = aboutWork ? Match.Empty : ResidencePhrase.Match(value);
        if (!areaName && !phrase.Success)
            return null;

        var recruiter = new CriterionPlan(CriterionEvaluator.Recruiter, PersonalCriterionKind.Area);
        var places = new List<string>();
        var list = phrase.Success ? value[phrase.Length..] : value;
        foreach (var raw in Regex.Split(list, @"[,;/]|\s+(?:hoặc|hay|và)\s+", Options, Timeout))
        {
            var part = Regex.Replace(raw.Trim(), @"^(?:(?:ưu\s*tiên|gần|quanh|tại|ở|khu\s*vực|phường|xã|thị\s*xã|thành\s*phố|tp\.?)\s*)+", string.Empty, Options, Timeout).Trim();
            if (part.Length == 0 || Regex.IsMatch(part, @"^(?:các\s*)?(?:(?:quận|huyện|phường|khu\s*vực)\s*)?lân\s*cận$", Options, Timeout))
                continue;

            part = Regex.Replace(part, @"^q(?:\.\s*|\s+)", "quận ", Options, Timeout);
            // "quận 1" keeps its prefix; "quận Cầu Giấy" is just "Cầu Giấy".
            part = Regex.Replace(part, @"^(?:quận|huyện)\s+(?=\p{L})", string.Empty, Options, Timeout);
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var numbered = Regex.IsMatch(part, @"^(?:quận|phường)\s*\d{1,2}$", Options, Timeout);
            if (!numbered && (words.Length > 4 || !words.All(word => char.IsUpper(word[0]))))
                return recruiter;
            places.Add(part);
        }

        return places.Count == 0 ? recruiter : new(CriterionEvaluator.System, PersonalCriterionKind.Area, Places: places);
    }

    private static CriterionPlan? ClassifyReputation(string name, string value)
    {
        // Outside experience counts for "Kinh nghiệm", and the system only knows work done here.
        if (name.Contains("kinh nghiệm", StringComparison.OrdinalIgnoreCase))
            return null;

        var noShow = NoShow.Match(value);
        if (noShow.Success)
            return new(CriterionEvaluator.System, PersonalCriterionKind.NoShow,
                Maximum: noShow.Groups["max"].Success
                    ? int.Parse(noShow.Groups["max"].Value, CultureInfo.InvariantCulture)
                    : 0);

        var completed = CompletedJobs.Match(value);
        return completed.Success
            ? new(CriterionEvaluator.System, PersonalCriterionKind.CompletedJobs,
                int.Parse(completed.Groups["min"].Value, CultureInfo.InvariantCulture))
            : null;
    }

    private static string Clean(string? text) =>
        (text ?? string.Empty).Normalize(NormalizationForm.FormC).Trim().TrimEnd('.', '!').Trim();
}
