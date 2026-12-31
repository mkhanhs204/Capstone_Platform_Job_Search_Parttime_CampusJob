using System.Net;
using System.Text;
using System.Text.Json;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations.Privacy;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Integrations.Documents;
using CampusJob.Infrastructure.Integrations.Gemini;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Integration.Tests;

public sealed class AiScreeningPrivacyPayloadTests
{
    private static readonly string[] CvLines =
    [
        "NGUYEN VAN MINH",
        "Date of birth: 15/05/2004    Gender: Male",
        "Phone: 0912 345 678    Email: minh.nguyen@sv.edu.vn",
        "Address: 12 Tran Thai Tong, Cau Giay, Ha Noi",
        "facebook.com/minh.nv",
        "Education: FPT University, third year, student id SE170123",
        "IELTS 7.5, TOEIC 850",
        "Barista at Highlands Coffee for 6 months, shift 18:00 - 22:00",
        "References",
        "Ms Lan, store manager, 0987 654 321"
    ];

    [Fact]
    public void Extractor_ReadsTheTextLayerOfARealPdf()
    {
        var text = new PdfPigTextExtractor().Extract(Pdf(CvLines));

        Assert.NotNull(text);
        Assert.Contains("IELTS 7.5", text);
        Assert.Contains("Highlands Coffee", text);
    }

    [Fact]
    public void Extractor_ReturnsNothingForAScanOrADamagedFile()
    {
        var extractor = new PdfPigTextExtractor();

        Assert.Null(extractor.Extract(Pdf([])));
        Assert.Null(extractor.Extract(Pdf(["Scan"])));
        Assert.Null(extractor.Extract(Encoding.ASCII.GetBytes("%PDF-1.7\nbroken")));
    }

    [Fact]
    public async Task GeminiRequest_HoldsNoPersonalValuesAndNoFiles()
    {
        var application = Application();
        var builder = new CandidateEvaluationInputBuilder(
            new FixedCvReader(Pdf(CvLines)), new PdfPigTextExtractor());

        var input = await builder.BuildAsync(
            "Pha chế", "Liên hệ quán: 0901234567", [new(1, "Ngoại ngữ", "IELTS từ 6.5", true)],
            "seeker-1", "cv-reference",
            "Em là Nguyễn Văn Minh, sinh năm 2004, gọi em qua 0912345678. Em rảnh thứ 2, 4, 6.",
            [
                new JobSeekerPortfolioMedia
                {
                    Id = 1, MediaType = PortfolioMediaType.Image, Caption = "Chứng chỉ của Nguyen Van Minh",
                    MediaUrl = "https://res.cloudinary.com/test-cloud/image/upload/minh-face.png"
                }
            ],
            application: application,
            reputationStats: (4.8, 3, 5, 0));

        Assert.Empty(AiPayloadPrivacyGuard.FindLeaks(input, CandidateIdentity.From(application.JobSeeker)));

        var request = await CaptureRequestAsync(input);
        using var document = JsonDocument.Parse(request);
        var parts = document.RootElement.GetProperty("contents")[0].GetProperty("parts");
        Assert.Equal(1, parts.GetArrayLength());
        Assert.DoesNotContain("inlineData", request);

        var sent = parts[0].GetProperty("text").GetString()!;
        using var payload = JsonDocument.Parse(sent);
        var readable = string.Join("\n", payload.RootElement.GetProperty("textSources").EnumerateArray()
            .Select(source => source.GetProperty("text").GetString())
            .Append(payload.RootElement.GetProperty("jobDescription").GetString()));

        foreach (var secret in new[]
                 {
                     "Nguyễn Văn Minh", "NGUYEN VAN MINH", "Nguyen Van Minh", "15/05/2004", "2004", "Male",
                     "0912", "345 678", "minh.nguyen", "Tran Thai Tong", "Cầu Giấy", "facebook", "cloudinary",
                     "minh-face", "SE170123", "Ms Lan", "0987", "0901234567", "15000"
                 })
            Assert.DoesNotContain(secret, readable, StringComparison.OrdinalIgnoreCase);

        foreach (var needed in new[]
                 {
                     "IELTS 7.5", "TOEIC 850", "Highlands Coffee", "6 months", "18:00 - 22:00", "FPT University",
                     "rảnh thứ 2, 4, 6", "Pha chế Espresso", "No-show"
                 })
            Assert.Contains(needed, readable);

        Assert.True(input.RedactionCounts!["phone"] > 0);
    }

    private static async Task<string> CaptureRequestAsync(CandidateEvaluationInput input)
    {
        const string answer = """
            { "evaluations": [ { "criterionId": 1, "matchStatus": "MATCH", "aiReason": "IELTS 7.5", "matchPercentage": 90 } ] }
            """;
        var handler = new CapturingHandler(JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text = answer } } } } }
        }));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://gemini.example/") };
        await new GeminiCandidateEvaluationClient(http,
            Options.Create(new GeminiOptions { Model = "test-model", ApiKey = "test-key" })).EvaluateAsync(input);
        return handler.Body!;
    }

    private static ApplicationEntity Application() => new()
    {
        JobSeekerId = "seeker-1",
        JobSeeker = new JobSeeker
        {
            Id = "seeker-1",
            User = new User
            {
                Id = "seeker-1", FullName = "Nguyễn Văn Minh", Username = "minhnv2004",
                Email = "minh.nguyen@sv.edu.vn", PhoneNumber = "0912345678",
                Gender = Gender.Male, DateOfBirth = new DateOnly(2004, 5, 15)
            },
            Address = "12 Trần Thái Tông, Cầu Giấy, Hà Nội",
            SelfIntroduction = "Mình là Minh, nam sinh viên, ở ngõ 5 Xuân Thủy.",
            JobSeekerPreference = new JobSeekerPreference { ExpectedSalaryMin = 15000 },
            JobSeekerSkills =
            [
                new JobSeekerSkill { SkillId = 1, Skill = new Skill { Id = 1, Name = "Pha chế Espresso" } }
            ]
        }
    };

    private static byte[] Pdf(IReadOnlyList<string> lines)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        for (var i = 0; i < lines.Count; i++)
            page.AddText(lines[i], 11, new PdfPoint(40, 780 - i * 20), font);
        return builder.Build();
    }

    private sealed class FixedCvReader(byte[] pdf) : ICandidateDocumentReader
    {
        public Task<CandidateDocument> ReadCvAsync(string resourceReference, string jobSeekerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CandidateDocument("cv", "application/pdf", pdf));
    }

    private sealed class CapturingHandler(string response) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json")
            };
        }
    }
}
