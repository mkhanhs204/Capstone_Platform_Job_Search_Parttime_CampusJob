using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations;
using CampusJob.Application.Features.CandidateEvaluations.Privacy;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Documents;
using Xunit.Abstractions;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

/// <summary>
/// Runs the made-up CVs in Fixtures/ai-cv (see make-cvs.mjs) through the same reading and masking a real
/// application goes through, and looks for anything personal in what would be sent.
/// </summary>
public sealed class AiScreeningFakeCvTests(ITestOutputHelper output)
{
    private sealed record Persona(
        string File, string FullName, Gender Gender, DateOnly DateOfBirth, string Address, string Email, string Phone,
        string[] MustNotBeSent, string[] MustBeSent);

    private static readonly Persona[] Personas =
    [
        new("thuong", "Trần Thị Thu Hà", Gender.Female, new(2005, 3, 7),
            "Số 5 ngõ 12 Phố Chùa Láng, Phường Láng Thượng, Đống Đa, Hà Nội", "thuha.tran@example.com", "0900000011",
            ["THU HÀ", "Thu Hà", "07/03/2005", "2005", "Nữ", "Chùa Láng", "Láng Thượng", "ngõ 12", "thuha", "example.com",
             "000 011", "facebook.com", "DH204567", "Em là Hà", "Hà rất mong"],
            ["Đại học Ngoại thương", "Circle K", "8 tháng", "18:00 - 22:00", "Excel", "IELTS 6.5", "GPA 3.4"]),
        new("hai-cot", "Lê Hoàng Nam", Gender.Male, new(2004, 11, 21),
            "28 Trần Đại Nghĩa, Bách Khoa, Hai Bà Trưng, Hà Nội", "nam.lehoang@example.com", "0900000022",
            ["HOÀNG NAM", "Hoàng Nam", "21/11/2004", "Nam sinh viên", "Giới tính\nNam", "Trần Đại Nghĩa", "0900000022",
             "lehoang", "linkedin", "example.com"],
            ["Đại học Bách khoa", "Highlands Coffee", "6 tháng", "Espresso", "TOEIC 800", "ASP.NET", "làm việc nhóm"]),
        new("tieng-anh", "Phạm Gia Bảo", Gender.Male, new(2003, 3, 14),
            "45 Nguyễn Trãi, Thanh Xuân, Hà Nội", "giabao.pham@example.com", "0900000033",
            ["PHAM GIA BAO", "name is Bao", "March 14", "2003", "Male", "male student", "22 years old", "Nguyen Trai",
             "Thanh Xuan", "000 033", "giabao", "github"],
            ["Uniqlo", "12 months", "weekend shifts", "IELTS 7.5", "Microsoft Excel"]),
        new("khong-dau", "Nguyễn Thị Kim Anh", Gender.Female, new(2005, 9, 2),
            "Số 9 ngõ 3 Nguyễn Khánh Toàn, Cầu Giấy, Hà Nội", "kimanh.nguyen@example.com", "0900000044",
            ["KIM ANH", "02-09-2005", "Gioi tinh: Nu", "Nguyen Khanh Toan", "Cau Giay", "ngo 3", "000.044", "kimanh",
             "example.com"],
            ["Gia su Toan lop 9", "1 nam", "nha hang 5 thang", "tieng Anh"]),
        new("tham-chieu", "Đỗ Minh Đức", Gender.Male, new(2004, 6, 30),
            "17 Lê Thanh Nghị, Bách Khoa, Hai Bà Trưng, Hà Nội", "duc.dominh@example.com", "0900000055",
            ["Minh Đức", "30 tháng 6", "2004", "030204000555", "Dân tộc Kinh", "000-055", "0900000055",
             "dominh", "Đỗ Văn Cường", "Lê Thanh Nghị", "Chị Mai", "000 066", "Hải Dương", "Anh Tuấn", "000 077", "mai.ql"],
            ["Shopee Express", "4 tháng", "kiểm đếm", "bằng A1"])
    ];

    [Fact]
    public async Task FakeCvs_ReachTheAiWithoutPersonalValues()
    {
        var problems = new List<string>();
        foreach (var persona in Personas)
        {
            var application = Application(persona);
            var builder = new CandidateEvaluationInputBuilder(new FixtureReader(persona.File), new PdfPigTextExtractor());
            var input = await builder.BuildAsync("Phục vụ", "Phục vụ bàn", [new(1, "Giao tiếp", "Tốt", true)],
                "seeker-1", "cv", null, [], application: application);
            var sent = string.Join("\n", input.TextSources.Where(source => source.SourceId == "cv").Select(source => source.Text))
                .Normalize(NormalizationForm.FormC).Replace("\r", string.Empty);
            output.WriteLine($"===== {persona.File} =====\n{sent}\n");

            // The value must be in the file to begin with, or not finding it later proves nothing.
            var raw = new PdfPigTextExtractor().Extract(FixtureReader.Bytes(persona.File))!
                .Normalize(NormalizationForm.FormC).Replace("\r", string.Empty);
            problems.AddRange(persona.MustNotBeSent.Where(value => !raw.Contains(value, StringComparison.OrdinalIgnoreCase))
                .Select(value => $"{persona.File}: \"{value}\" is not in the CV"));

            var leaks = AiPayloadPrivacyGuard.FindLeaks(input, CandidateIdentity.From(application.JobSeeker));
            if (leaks.Count > 0)
                problems.Add($"{persona.File}: guard stops the call ({string.Join(", ", leaks)})");
            problems.AddRange(persona.MustNotBeSent.Where(value => sent.Contains(value, StringComparison.OrdinalIgnoreCase))
                .Select(value => $"{persona.File}: leaked \"{value}\""));
            problems.AddRange(persona.MustBeSent.Where(value => !sent.Contains(value, StringComparison.OrdinalIgnoreCase))
                .Select(value => $"{persona.File}: lost \"{value}\""));
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public async Task ScannedCv_IsLeftForAPersonToRead()
    {
        var builder = new CandidateEvaluationInputBuilder(new FixtureReader("anh-quet"), new PdfPigTextExtractor());

        var error = await Assert.ThrowsAsync<CandidateManualReviewException>(() => builder.BuildAsync(
            "Phục vụ", "Phục vụ bàn", [], "seeker-1", "cv", null, []));

        Assert.Equal(CandidateManualReviewException.CvUnreadable, error.Reason);
    }

    private static ApplicationEntity Application(Persona persona) => new()
    {
        JobSeekerId = "seeker-1",
        JobSeeker = new JobSeeker
        {
            Id = "seeker-1",
            Address = persona.Address,
            User = new User
            {
                Id = "seeker-1", FullName = persona.FullName, Username = persona.Email.Split('@')[0],
                Email = persona.Email, PhoneNumber = persona.Phone, Gender = persona.Gender,
                DateOfBirth = persona.DateOfBirth
            }
        }
    };

    private sealed class FixtureReader(string name) : ICandidateDocumentReader
    {
        public Task<CandidateDocument> ReadCvAsync(string resourceReference, string jobSeekerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CandidateDocument("cv", "application/pdf", Bytes(name)));

        public static byte[] Bytes(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ai-cv", name + ".pdf"));
    }
}
