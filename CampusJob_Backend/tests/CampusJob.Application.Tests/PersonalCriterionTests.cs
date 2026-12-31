using System.Text.RegularExpressions;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class PersonalCriterionTests
{
    [Theory]
    [InlineData("Giới tính", "Nữ")]
    [InlineData("Yêu cầu", "Nữ")]
    [InlineData("Yêu cầu", "Nam/Nữ")]
    [InlineData("Yêu cầu", "Nữ, có kinh nghiệm bán hàng")]
    [InlineData("Ứng viên", "Ưu tiên nữ")]
    [InlineData("Ứng viên", "Chỉ tuyển nam")]
    [InlineData("Ngoại hình", "Nhân viên nữ, ưa nhìn")]
    [InlineData("Bốc xếp", "Sinh viên nam có sức khoẻ")]
    [InlineData("Ứng viên", "Nam giới, chịu khó")]
    [InlineData("Gender", "Female")]
    [InlineData("Đối tượng", "Nữ 18-25")]
    [InlineData("Đối tượng", "Tuyển 2 nam")]
    [InlineData("Đối tượng", "sinh viên (nữ)")]
    [InlineData("Đối tượng", "Con gái")]
    [InlineData("Ngoại hình", "Cao trên 1m60, nữ")]
    public void Gender_IsLeftToTheRecruiter(string name, string value)
    {
        var plan = PersonalCriterionClassifier.Classify(name, value);

        Assert.Equal(CriterionEvaluator.Recruiter, plan.Evaluator);
        Assert.Equal(PersonalCriterionKind.Gender, plan.Kind);
    }

    [Theory]
    [InlineData("Hôn nhân", "Độc thân")]
    [InlineData("Tình trạng hôn nhân", "Không yêu cầu")]
    [InlineData("Yêu cầu", "Chưa lập gia đình")]
    [InlineData("Dân tộc", "Kinh")]
    [InlineData("Tôn giáo", "Không")]
    [InlineData("Quê quán", "Hà Nội")]
    [InlineData("Yêu cầu", "Ưu tiên người có quê ở Nam Định")]
    [InlineData("Ưu tiên", "Đảng viên")]
    public void PrivateLife_IsLeftToTheRecruiter(string name, string value) =>
        Assert.Equal(new CriterionPlan(CriterionEvaluator.Recruiter, PersonalCriterionKind.PrivateLife),
            PersonalCriterionClassifier.Classify(name, value));

    [Theory]
    [InlineData("Khu vực", "Nam Từ Liêm")]
    [InlineData("Ngôn ngữ", "Giao tiếp được với khách Việt Nam")]
    [InlineData("Kinh nghiệm", "Từ 5 năm trở lên")]
    [InlineData("Kinh nghiệm", "Đã làm 1 năm tại quán cà phê")]
    [InlineData("Kinh nghiệm", "Từng kèm sinh viên năm nhất")]
    [InlineData("Giọng nói", "Giọng miền Nam dễ nghe")]
    [InlineData("Năng khiếu", "Múa dân tộc")]
    [InlineData("Kỹ năng", "Chơi nhạc cụ dân tộc")]
    [InlineData("Tính cách", "Thân thiện, hòa đồng như gia đình")]
    [InlineData("Sức khỏe", "Đủ sức làm ca đêm 22:00–06:00")]
    [InlineData("Trông trẻ", "Từng trông trẻ từ 2 tuổi")]
    [InlineData("Dạy học", "Kèm được học sinh 10 - 12 tuổi")]
    [InlineData("Kinh nghiệm", "Đã làm từ 2 công việc phục vụ quán ăn")]
    [InlineData("Đúng giờ", "Sẵn sàng đến trước ca 10 phút, không vắng ca")]
    [InlineData("Kinh nghiệm", "Ở vị trí thu ngân")]
    [InlineData("Kỹ năng", "Sống tích cực")]
    [InlineData("Ngoại ngữ", "Ở mức B1")]
    [InlineData("Tính cách", "Sống có trách nhiệm")]
    [InlineData("Thiết bị", "nhà có wifi")]
    [InlineData("Ẩm thực", "Nhà hàng Nhật, Hàn")]
    [InlineData("Địa chỉ email chuyên nghiệp", "Có")]
    [InlineData("Đa nhiệm", "2 việc")]
    [InlineData("Dạy kèm", "Kèm nữ sinh lớp 9")]
    [InlineData("Dụng cụ", "Cần nam châm bảng")]
    [InlineData("Bán hàng", "Bán giày nam, nữ")]
    [InlineData("Bán hàng", "Bán quần áo nam; nữ")]
    [InlineData("Kinh nghiệm", "Ở Highlands Coffee")]
    [InlineData("Kỹ năng", "Ở Excel mức khá")]
    [InlineData("Kinh nghiệm", "Sống ở nước ngoài 1 năm")]
    public void OtherCriteria_StillGoToTheAi_OrAreNotGender(string name, string value)
    {
        var plan = PersonalCriterionClassifier.Classify(name, value);

        Assert.NotEqual(PersonalCriterionKind.Gender, plan.Kind);
        if (name != "Khu vực")
            Assert.Equal(CriterionEvaluator.Ai, plan.Evaluator);
    }

    [Theory]
    [InlineData("Q. Cầu Giấy", "Cầu Giấy")]
    [InlineData("Q.1", "quận 1")]
    public void Area_ReadsTheShortDistrictPrefix(string value, string place)
    {
        var plan = PersonalCriterionClassifier.Classify("Khu vực", value);

        Assert.Equal(CriterionEvaluator.System, plan.Evaluator);
        Assert.Equal([place], plan.Places);
    }

    [Theory]
    [InlineData("Độ tuổi", "18 - 25", 18, 25, false)]
    [InlineData("Độ tuổi", "Từ 18 tuổi", 18, null, false)]
    [InlineData("Yêu cầu", "Đủ 18 tuổi trở lên", 18, null, false)]
    [InlineData("Yêu cầu", "18–25 tuổi", 18, 25, false)]
    [InlineData("Yêu cầu", "Sinh viên từ 18 đến 25 tuổi.", 18, 25, false)]
    [InlineData("Độ tuổi", "Dưới 30 tuổi", null, 29, false)]
    [InlineData("Tuổi", "Không quá 30 tuổi", null, 30, false)]
    [InlineData("Năm sinh", "Sinh năm 2003–2006", 2003, 2006, true)]
    [InlineData("Năm sinh", "Sinh từ 2005 trở về trước", null, 2005, true)]
    [InlineData("Năm sinh", "Sinh năm 2004", 2004, 2004, true)]
    [InlineData("Năm sinh", "2003 - 2006", 2003, 2006, true)]
    [InlineData("Đủ 18 tuổi", "Bắt buộc", 18, null, false)]
    [InlineData("Độ tuổi trên 18", "Có", 18, null, false)]
    public void Age_IsCheckedByTheSystem(string name, string value, int? minimum, int? maximum, bool byBirthYear)
    {
        var plan = PersonalCriterionClassifier.Classify(name, value);

        Assert.Equal(
            new CriterionPlan(CriterionEvaluator.System, PersonalCriterionKind.Age, minimum, maximum, byBirthYear), plan);
    }

    [Theory]
    [InlineData("Yêu cầu", "Từ 18 tuổi, có kinh nghiệm bán hàng")]
    [InlineData("Độ tuổi", "Sinh viên năm 2 trở lên")]
    [InlineData("Tuổi", "sinh năm 2000 trở lên")]
    [InlineData("Độ tuổi", "25-18 tuổi")]
    public void Age_MixedOrUnclear_IsLeftToTheRecruiter(string name, string value) =>
        Assert.Equal(CriterionEvaluator.Recruiter, PersonalCriterionClassifier.Classify(name, value).Evaluator);

    [Theory]
    [InlineData("Khu vực", "Cầu Giấy, Nam Từ Liêm", "Số 5 Xuân Thủy, Cầu Giấy, Hà Nội", CriteriaMatchStatus.Match)]
    [InlineData("Nơi ở", "Quận Cầu Giấy hoặc lân cận", "Phường Dịch Vọng, quận cầu giấy", CriteriaMatchStatus.Match)]
    [InlineData("Yêu cầu", "Sống tại quận 1", "12 Lê Lợi, Quận 1, TP.HCM", CriteriaMatchStatus.Match)]
    [InlineData("Yêu cầu", "Sống tại quận 1", "Quận 12, TP.HCM", CriteriaMatchStatus.Unknown)]
    [InlineData("Khu vực", "Cầu Giấy", "Hà Đông, Hà Nội", CriteriaMatchStatus.Unknown)]
    [InlineData("Khu vực", "Cầu Giấy", null, CriteriaMatchStatus.Unknown)]
    public void Area_MatchesOnlyOnThePlaceName(string name, string value, string? address, CriteriaMatchStatus expected)
    {
        var plan = PersonalCriterionClassifier.Classify(name, value);
        Assert.Equal(PersonalCriterionKind.Area, plan.Kind);
        Assert.Equal(CriterionEvaluator.System, plan.Evaluator);

        Assert.Equal(expected, Evaluate(plan, address: address).MatchStatus);
    }

    [Fact]
    public void Area_WithoutAPlaceName_IsLeftToTheRecruiter() =>
        Assert.Equal(CriterionEvaluator.Recruiter,
            PersonalCriterionClassifier.Classify("Nơi ở", "gần quán, đi lại tiện").Evaluator);

    [Theory]
    [InlineData("Không vắng ca", 0, 0, CriteriaMatchStatus.Match)]
    [InlineData("Chưa từng bỏ ca", 1, 0, CriteriaMatchStatus.NoMatch)]
    [InlineData("Vắng không quá 2 lần", 2, 0, CriteriaMatchStatus.Match)]
    [InlineData("Đã làm từ 3 việc", 0, 3, CriteriaMatchStatus.Match)]
    [InlineData("Đã hoàn thành ít nhất 3 công việc trên CampusJob", 0, 2, CriteriaMatchStatus.NoMatch)]
    public void Reputation_IsCheckedWhenTheCriterionGivesANumber(
        string value, int noShows, int completed, CriteriaMatchStatus expected)
    {
        var plan = PersonalCriterionClassifier.Classify("Uy tín", value);
        Assert.Equal(CriterionEvaluator.System, plan.Evaluator);

        Assert.Equal(expected, Evaluate(plan, reputation: (null, 0, completed, noShows)).MatchStatus);
    }

    [Theory]
    [InlineData(2008, 12, 30, CriteriaMatchStatus.Match)]
    [InlineData(2008, 12, 31, CriteriaMatchStatus.NoMatch)]
    public void Age_CountsTheBirthday(int year, int month, int day, CriteriaMatchStatus expected)
    {
        var result = Evaluate(PersonalCriterionClassifier.Classify("Độ tuổi", "Từ 18 tuổi"),
            dateOfBirth: new DateOnly(year, month, day));

        Assert.Equal(expected, result.MatchStatus);
        Assert.DoesNotContain(year.ToString(), result.AiReason);
    }

    [Fact]
    public void Age_WithoutADateOfBirth_IsUnknown() =>
        Assert.Equal(CriteriaMatchStatus.Unknown,
            Evaluate(PersonalCriterionClassifier.Classify("Độ tuổi", "18 - 25")).MatchStatus);

    [Fact]
    public void EveryCriterionInTheDemoData_StillGoesToTheAi()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docs", "database", "seed_demo_defense.sql")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var sql = File.ReadAllText(Path.Combine(directory.FullName, "docs", "database", "seed_demo_defense.sql"));
        var start = sql.IndexOf("INSERT INTO `job_candidate_criteria`", StringComparison.Ordinal);
        var rows = Regex.Matches(sql[start..sql.IndexOf(';', sql.IndexOf("VALUES", start, StringComparison.Ordinal))],
            @"\(\s*\d+,\s*\d+,\s*'((?:[^'\\]|\\.|'')*)',\s*'((?:[^'\\]|\\.|'')*)',\s*[01]\s*\)");

        Assert.True(rows.Count > 100, $"Only {rows.Count} rows were read.");
        Assert.Empty(rows
            .Select(row => (Name: row.Groups[1].Value, Value: row.Groups[2].Value))
            .Where(row => PersonalCriterionClassifier.Classify(row.Name, row.Value).Evaluator != CriterionEvaluator.Ai));
    }

    [Fact]
    public void Percentage_IgnoresCriteriaLeftToTheRecruiter()
    {
        var skill = new JobCandidateCriterion { Id = 1, CriterionName = "Kỹ năng", CriterionValue = "Pha chế", IsRequired = true };
        var gender = new JobCandidateCriterion { Id = 2, CriterionName = "Giới tính", CriterionValue = "Nữ", IsRequired = true };
        var results = new Dictionary<long, ApplicationCriteriaResult>
        {
            [1] = new() { CriterionId = 1, MatchStatus = CriteriaMatchStatus.Match, MatchPercentage = 80 },
            [2] = new() { CriterionId = 2, MatchStatus = CriteriaMatchStatus.NoMatch, MatchPercentage = 0 }
        };

        var percentage = CandidateMatchPercentage.Calculate(AiScreeningTaskStatus.Completed, [skill, gender], results);

        Assert.Equal(80m, percentage);
        Assert.Equal("PRIORITY_REVIEW", CandidateMatchPercentage.GetRecommendation(
            AiScreeningTaskStatus.Completed, percentage, [skill, gender], results));
        Assert.Null(CandidateMatchPercentage.Calculate(AiScreeningTaskStatus.Completed, [gender], results));
        Assert.Null(CandidateMatchPercentage.GetRecommendation(AiScreeningTaskStatus.Completed, null, [gender], results));
    }

    private static Application.Abstractions.ExternalServices.CandidateCriterionEvaluation Evaluate(
        CriterionPlan plan, DateOnly? dateOfBirth = null, string? address = null,
        (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputation = null) =>
        PersonalCriterionEvaluator.Evaluate(1, plan, dateOfBirth, address, reputation, new DateOnly(2026, 12, 30));
}
