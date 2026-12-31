using System.Text;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.CandidateEvaluations.Privacy;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;

namespace CampusJob.Application.Features
    .CandidateEvaluations.Services;

public sealed class CandidateEvaluationInputBuilder(
    ICandidateDocumentReader documentReader,
    IPdfTextExtractor textExtractor)
{
    /// <summary>Builds what the AI is allowed to see: text only, with personal data removed.</summary>
    public async Task<CandidateEvaluationInput> BuildAsync(
        string jobTitle,
        string jobDescription,
        IReadOnlyList<CandidateCriterionInput> criteria,
        string jobSeekerId,
        string? cvSnapshotUrl,
        string? coverLetter,
        IReadOnlyList<JobSeekerPortfolioMedia> portfolioSnapshot,
        CancellationToken cancellationToken = default,
        Domain.Entities.Application? application = null,
        (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null)
    {
        var identity = CandidateIdentity.From(application?.JobSeeker);
        var counts = new Dictionary<string, int>();
        var textSources = new List<CandidateTextSource>();

        textSources.AddRange(BuildProfileTextSources(application, reputationStats, counts));

        // Only the CV the seeker attached to this application, never the one kept on the profile.
        if (!string.IsNullOrWhiteSpace(cvSnapshotUrl))
        {
            var cvText = await ReadCvTextAsync(cvSnapshotUrl, jobSeekerId, cancellationToken);
            textSources.Add(new CandidateTextSource("cv", CandidateTextRedactor.Redact(cvText, identity, counts)));
        }

        if (!string.IsNullOrWhiteSpace(coverLetter))
        {
            textSources.Add(new CandidateTextSource(
                "cover-letter",
                CandidateTextRedactor.Redact(coverLetter, identity, counts)));
        }

        // Images and links are never sent: they show faces and names. Captions and counts are enough.
        foreach (var media in portfolioSnapshot.OrderBy(media => media.DisplayOrder).ThenBy(media => media.Id))
        {
            if (!string.IsNullOrWhiteSpace(media.Caption))
                textSources.Add(new CandidateTextSource(
                    $"portfolio:{media.Id}:caption",
                    CandidateTextRedactor.Redact(media.Caption, identity, counts)));
        }

        if (portfolioSnapshot.Count > 0)
        {
            textSources.Add(new CandidateTextSource("portfolio:summary",
                $"Portfolio trên hồ sơ có {portfolioSnapshot.Count} mục: " +
                $"{portfolioSnapshot.Count(media => media.MediaType == PortfolioMediaType.Image)} hình ảnh, " +
                $"{portfolioSnapshot.Count(media => media.MediaType == PortfolioMediaType.Video)} video, " +
                $"{portfolioSnapshot.Count(media => media.MediaType == PortfolioMediaType.Link)} liên kết. " +
                "Hệ thống không gửi nội dung tệp và liên kết."));
        }

        return new CandidateEvaluationInput(
            JobTitle: CandidateTextRedactor.RedactContacts(jobTitle, counts),
            JobDescription: CandidateTextRedactor.RedactContacts(jobDescription, counts),
            Criteria: criteria
                .Select(criterion => criterion with
                {
                    Name = CandidateTextRedactor.RedactContacts(criterion.Name, counts),
                    Value = CandidateTextRedactor.RedactContacts(criterion.Value, counts)
                })
                .ToArray(),
            TextSources: textSources)
        {
            RedactionCounts = counts
        };
    }

    private async Task<string> ReadCvTextAsync(string cvSnapshotUrl, string jobSeekerId, CancellationToken cancellationToken)
    {
        CandidateDocument cv;
        try
        {
            cv = await documentReader.ReadCvAsync(cvSnapshotUrl, jobSeekerId, cancellationToken);
        }
        catch (AppException ex) when (
            ex.ErrorCode == ErrorCode.CvStorageReferenceInvalid ||
            ex.ErrorCode == ErrorCode.CvNotFound)
        {
            throw new CandidateManualReviewException(CandidateManualReviewException.CvUnavailable);
        }
        catch (InvalidDataException)
        {
            throw new CandidateManualReviewException(CandidateManualReviewException.CvUnavailable);
        }

        return textExtractor.Extract(cv.Content)
            ?? throw new CandidateManualReviewException(CandidateManualReviewException.CvUnreadable);
    }

    public static IReadOnlyList<CandidateTextSource> BuildProfileTextSources(
        Domain.Entities.Application? application,
        (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)? reputationStats = null,
        IDictionary<string, int>? redactionCounts = null)
    {
        var seeker = application?.JobSeeker;
        if (seeker is null)
            return Array.Empty<CandidateTextSource>();

        var user = seeker.User;
        var identity = CandidateIdentity.From(seeker);
        string Clean(string? text) => CandidateTextRedactor.Redact(text, identity, redactionCounts);
        var hasStructuredProfileData =
            user is not null ||
            !string.IsNullOrWhiteSpace(seeker.Address) ||
            !string.IsNullOrWhiteSpace(seeker.SelfIntroduction) ||
            (seeker.JobSeekerSkills is { Count: > 0 }) ||
            (seeker.WorkExperiences is { Count: > 0 }) ||
            (seeker.JobSeekerSchedules is { Count: > 0 }) ||
            (seeker.JobSeekerSpecificBusyDates is { Count: > 0 }) ||
            seeker.JobSeekerPreference is not null ||
            (seeker.JobSeekerPreferredCategories is { Count: > 0 }) ||
            reputationStats.HasValue;

        if (!hasStructuredProfileData)
            return Array.Empty<CandidateTextSource>();

        var sources = new List<CandidateTextSource>();

        // Name, gender, age, address and contacts stay here. Only what the seeker wrote about themself is sent.
        if (!string.IsNullOrWhiteSpace(seeker.SelfIntroduction))
        {
            sources.Add(new CandidateTextSource("profile:introduction",
                "Giới thiệu bản thân trên hồ sơ: " + Clean(seeker.SelfIntroduction)));
        }

        // 2. Kỹ năng chuyên môn trên hồ sơ
        var skillsSb = new StringBuilder();
        skillsSb.AppendLine("=== KỸ NĂNG CHUYÊN MÔN TRÊN HỒ SƠ SINH VIÊN ===");
        var validSkills = (seeker.JobSeekerSkills ?? Array.Empty<JobSeekerSkill>())
            .Where(s => s.Skill is not null && !string.IsNullOrWhiteSpace(s.Skill.Name))
            .OrderBy(s => s.Skill.Name)
            .ToList();

        if (validSkills.Count > 0)
        {
            foreach (var item in validSkills)
            {
                skillsSb.AppendLine(
                    $"- {item.Skill.Name.Trim()} (Mức độ thành thạo: {FormatProficiencyVi(item.ProficiencyLevel)})");
            }
        }
        else
        {
            skillsSb.AppendLine("- Chưa cập nhật danh sách kỹ năng trên hồ sơ trực tuyến.");
        }
        sources.Add(new CandidateTextSource("profile:skills", skillsSb.ToString().Trim()));

        // 3. Kinh nghiệm làm việc trên hồ sơ
        var expSb = new StringBuilder();
        expSb.AppendLine("=== KINH NGHIỆM LÀM VIỆC TRÊN HỒ SƠ SINH VIÊN ===");
        var experiences = (seeker.WorkExperiences ?? Array.Empty<JobSeekerWorkExperience>())
            .OrderByDescending(e => e.IsCurrent)
            .ThenByDescending(e => e.StartDate)
            .ThenByDescending(e => e.Id)
            .ToList();

        if (experiences.Count > 0)
        {
            for (var i = 0; i < experiences.Count; i++)
            {
                var exp = experiences[i];
                var durationMonths = EstimateDurationMonths(exp.StartDate, exp.EndDate, exp.IsCurrent);

                expSb.AppendLine(
                    $"{i + 1}. Vị trí: {Clean(exp.Role)} | Đơn vị/Tổ chức: {Clean(exp.Organization)} | Hình thức: {FormatEmploymentTypeVi(exp.EmploymentType)}");
                expSb.AppendLine(
                    $"   - Thời gian: khoảng {durationMonths} tháng{(exp.IsCurrent ? " (đang làm)" : string.Empty)}");
                if (!string.IsNullOrWhiteSpace(exp.RecurringShift))
                {
                    expSb.AppendLine($"   - Ca làm việc từng đảm nhận: {Clean(exp.RecurringShift)}");
                }
                if (!string.IsNullOrWhiteSpace(exp.Description))
                {
                    expSb.AppendLine($"   - Mô tả chi tiết công việc: {Clean(exp.Description)}");
                }
                if (exp.Evidence is { Count: > 0 })
                {
                    expSb.AppendLine($"   - Có {exp.Evidence.Count} tệp minh chứng công việc đính kèm");
                }
            }
        }
        else
        {
            expSb.AppendLine("- Chưa khai báo mục kinh nghiệm làm việc trên hồ sơ trực tuyến.");
        }
        sources.Add(new CandidateTextSource("profile:work-experiences", expSb.ToString().Trim()));

        // 4. Lịch rảnh/bận & Ca làm việc đăng ký ứng tuyển
        var scheduleSb = new StringBuilder();
        scheduleSb.AppendLine("=== CA LÀM VIỆC ĐĂNG KÝ ỨNG TUYỂN ===");
        if (application?.Job is { } job)
        {
            scheduleSb.AppendLine(
                $"- Hình thức công việc: {(job.IsRemote ? "Làm việc từ xa / Online" : "Làm việc trực tiếp")}");
            if (job.Category is not null && !string.IsNullOrWhiteSpace(job.Category.Name))
            {
                scheduleSb.AppendLine($"- Ngành nghề tin tuyển dụng: {job.Category.Name}");
            }
            if (job.Salary.HasValue)
            {
                var salaryDisp = SalaryNormalizer.FormatSalary(job.Salary, job.SalaryType);
                var equivRate = SalaryNormalizer.CalculateEquivalentHourlyRate(job);
                scheduleSb.AppendLine($"- Mức lương tin tuyển dụng: {salaryDisp} (Quy đổi tương đương ~{equivRate:N0} VNĐ/giờ)");
            }
        }
        if (application?.JobRecurringShift is { } recShift)
        {
            var days = ApplicationWorkSchedule.GetRecurringDays(application);
            var formattedDays = days.Count == 0
                ? "Chưa xác định"
                : string.Join(", ", days.Select(day => FormatScheduleDayVi((ScheduleDay)(day - 1))));
            scheduleSb.AppendLine(
                $"- Ca cố định ứng viên đã đăng ký | Ngày làm việc theo cấu hình: {formattedDays} | Khung giờ: {recShift.StartTime:hh\\:mm} - {recShift.EndTime:hh\\:mm} | Giai đoạn: {recShift.StartDate:dd/MM/yyyy} - {recShift.EndDate:dd/MM/yyyy}");
        }
        else if (application?.JobTimeSlot is { } timeSlot && timeSlot.WorkDate != DateOnly.MinValue)
        {
            scheduleSb.AppendLine(
                $"- Ứng viên đã chủ động đăng ký Ca làm việc ngày: {timeSlot.WorkDate:dd/MM/yyyy} | Khung giờ: {timeSlot.StartTime:hh\\:mm} - {timeSlot.EndTime:hh\\:mm}");
        }

        /* Tạm tắt đọc Lịch rảnh/bận cá nhân (JobSeekerSchedules & JobSeekerSpecificBusyDates) khi chấm AI:
           Sinh viên chủ động nộp đơn vào ca nào đã là cam kết cho ca đó, tránh đánh rớt oan nếu lịch cá nhân cũ chưa cập nhật.
        var schedules = (seeker.JobSeekerSchedules ?? Array.Empty<JobSeekerSchedule>())
            .OrderBy(s => s.DayOfWeek)
            .ToList();

        if (schedules.Count > 0)
        {
            scheduleSb.AppendLine("- Lịch bận/rảnh cố định hàng tuần đã khai báo trên hệ thống:");
            foreach (var day in Enum.GetValues<ScheduleDay>())
            {
                var daySchedule = schedules.FirstOrDefault(s => s.DayOfWeek == day);
                var busySlots = daySchedule?.JobSeekerBusySlots?
                    .Where(bs => bs.TimeSlot is not null)
                    .OrderBy(bs => bs.TimeSlot.StartTime)
                    .Select(bs => $"{bs.TimeSlot.StartTime:hh\\:mm}-{bs.TimeSlot.EndTime:hh\\:mm}")
                    .ToList() ?? new List<string>();

                if (busySlots.Count == 0)
                {
                    scheduleSb.AppendLine($"  + {FormatScheduleDayVi(day)}: Rảnh cả ngày");
                }
                else
                {
                    scheduleSb.AppendLine(
                        $"  + {FormatScheduleDayVi(day)}: Bận khung giờ ({string.Join(", ", busySlots)}), các khung giờ còn lại trong ngày đều rảnh");
                }
            }
        }
        else
        {
            scheduleSb.AppendLine(
                "- Lịch tuần trên hệ thống: Chưa thiết lập lịch rảnh/bận cố định trên hệ thống (không mặc định là rảnh toàn thời gian; hãy đối chiếu thêm từ thư giới thiệu, CV hoặc cam kết ca đã chọn).");
        }

        var specificBusyDates = (seeker.JobSeekerSpecificBusyDates ?? Array.Empty<JobSeekerSpecificBusyDate>())
            .OrderBy(d => d.BusyDate)
            .ThenBy(d => d.TimeSlot?.StartTime)
            .ToList();

        if (specificBusyDates.Count > 0)
        {
            scheduleSb.AppendLine("- Ngày nghỉ / bận đột xuất đã đăng ký:");
            foreach (var item in specificBusyDates)
            {
                var slotStr = item.TimeSlot is not null
                    ? $"{item.TimeSlot.StartTime:hh\\:mm}-{item.TimeSlot.EndTime:hh\\:mm}"
                    : "Không rõ khung giờ";
                var noteStr = !string.IsNullOrWhiteSpace(item.Note) ? $" (Ghi chú: {item.Note.Trim()})" : "";
                scheduleSb.AppendLine($"  + Ngày {item.BusyDate:dd/MM/yyyy}: Bận khung giờ {slotStr}{noteStr}");
            }
        }
        */
        sources.Add(new CandidateTextSource("profile:schedule-and-shift", scheduleSb.ToString().Trim()));

        // 5. Kỳ vọng công việc & Lịch sử uy tín trên CampusJob
        var prefRepSb = new StringBuilder();
        prefRepSb.AppendLine("=== NGÀNH YÊU THÍCH & CHỈ SỐ UY TÍN TRÊN HỆ THỐNG CAMPUSJOB ===");
        var prefCats = (seeker.JobSeekerPreferredCategories ?? Array.Empty<JobSeekerPreferredCategory>())
            .Where(pc => pc.Category is not null && !string.IsNullOrWhiteSpace(pc.Category.Name))
            .Select(pc => pc.Category.Name.Trim())
            .ToList();
        if (prefCats.Count > 0)
        {
            prefRepSb.AppendLine($"- Nhóm ngành nghề yêu thích của sinh viên: {string.Join(", ", prefCats)}");
        }
        if (reputationStats is { } rep)
        {
            var ratingStr = rep.AverageRating.HasValue && rep.TotalReviews >= CandidateReviewPolicy.MinimumReviewsForAiScreening
                ? $"{rep.AverageRating.Value:0.0}/5.0 sao ({rep.TotalReviews} lượt đánh giá công việc Online / Dự án)"
                : $"Chưa đủ dữ liệu đánh giá chất lượng (hiện có {rep.TotalReviews}/{CandidateReviewPolicy.MinimumReviewsForAiScreening} lượt đánh giá tối thiểu; công việc theo ca trực tiếp không áp dụng chấm sao — không dùng điểm sao để đánh giá tiêu cực ứng viên)";
            prefRepSb.AppendLine($"- Điểm đánh giá chất lượng công việc Online / Dự án từ nhà tuyển dụng trước: {ratingStr}");
            prefRepSb.AppendLine($"- Số công việc đã hoàn thành trên CampusJob (toàn thời gian): {rep.CompletedCount}");
            prefRepSb.AppendLine($"- Số lần vắng mặt ca làm (No-show) trong {CandidateReviewPolicy.NoShowRollingWindowMonths} tháng gần nhất: {rep.NoShowCount} lần");
        }
        sources.Add(new CandidateTextSource("profile:preferences-and-reputation", prefRepSb.ToString().Trim()));

        return sources;
    }

    private static string FormatProficiencyVi(ProficiencyLevel? level) => level switch
    {
        ProficiencyLevel.Beginner => "Cơ bản (Beginner)",
        ProficiencyLevel.Intermediate => "Trung bình / Khá (Intermediate)",
        ProficiencyLevel.Advanced => "Thành thạo / Tốt (Advanced)",
        _ => "Đã trang bị"
    };

    private static string FormatEmploymentTypeVi(EmploymentType type) => type switch
    {
        EmploymentType.FullTime => "Toàn thời gian (Full-time)",
        EmploymentType.PartTime => "Bán thời gian (Part-time)",
        EmploymentType.Internship => "Thực tập sinh (Internship)",
        EmploymentType.Volunteer => "Tình nguyện / Ngoại khóa (Volunteer)",
        _ => "Khác"
    };

    private static string FormatScheduleDayVi(ScheduleDay day) => day switch
    {
        ScheduleDay.Monday => "Thứ Hai",
        ScheduleDay.Tuesday => "Thứ Ba",
        ScheduleDay.Wednesday => "Thứ Tư",
        ScheduleDay.Thursday => "Thứ Năm",
        ScheduleDay.Friday => "Thứ Sáu",
        ScheduleDay.Saturday => "Thứ Bảy",
        ScheduleDay.Sunday => "Chủ Nhật",
        _ => day.ToString()
    };

    private static int EstimateDurationMonths(DateOnly startDate, DateOnly? endDate, bool isCurrent)
    {
        var effectiveEnd = isCurrent
            ? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7))
            : endDate ?? startDate;
        if (effectiveEnd < startDate)
            return 1;
        var months = (effectiveEnd.Year - startDate.Year) * 12 + (effectiveEnd.Month - startDate.Month) + 1;
        return Math.Max(1, months);
    }
}
