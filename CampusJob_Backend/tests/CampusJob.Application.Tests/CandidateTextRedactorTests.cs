using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.CandidateEvaluations.Privacy;

namespace CampusJob.Application.Tests;

public class CandidateTextRedactorTests
{
    private static readonly CandidateIdentity Minh = new(
        "Nguyễn Văn Minh", "minhnv2004", "minh.nguyen@sv.edu.vn", "0912345678",
        "Số 12 ngõ 34 Trần Thái Tông, Phường Dịch Vọng, Hà Nội", new DateOnly(2004, 5, 15));

    [Theory]
    [InlineData("Em là Nguyễn Văn Minh.", "Nguyễn Văn Minh")]
    [InlineData("NGUYEN VAN MINH", "NGUYEN VAN MINH")]
    [InlineData("Ho ten: nguyen van minh", "nguyen van minh")]
    [InlineData("Minh Nguyen Van", "Minh Nguyen")]
    [InlineData("Tài khoản: NguyenVanMinh", "NguyenVanMinh")]
    [InlineData("Bạn bè gọi là Văn Minh.", "Văn Minh")]
    [InlineData("Chào anh chị, em là Minh, sinh viên năm 3.", "Minh")]
    [InlineData("Trân trọng,\nMinh", "Minh")]
    [InlineData("Liên hệ: minh.nguyen@sv.edu.vn", "minh.nguyen")]
    [InlineData("Mail phụ abc.xyz+job@gmail.com nhé", "abc.xyz")]
    [InlineData("SĐT 0912 345 678", "345 678")]
    [InlineData("Gọi +84 912.345.678", "912")]
    [InlineData("Số của mẹ: 038-765-4321", "765")]
    [InlineData("https://www.facebook.com/minh.nv", "facebook")]
    [InlineData("github.com/minhdev", "minhdev")]
    [InlineData("CCCD 001204012345", "001204012345")]
    [InlineData("Mã SE170123, lớp K17", "SE170123")]
    [InlineData("MSSV: 20215678", "20215678")]
    [InlineData("Ngày sinh: 15/05/2004", "2004")]
    [InlineData("DOB: May 15, 2004", "2004")]
    [InlineData("Em sinh năm 2004 ở Nam Định.", "2004")]
    [InlineData("Em 21 tuổi.", "21 tuổi")]
    [InlineData("Giới tính: Nam", "Nam")]
    [InlineData("Em là nam sinh viên chăm chỉ.", "nam sinh")]
    [InlineData("Họ tên đệm khác\nNữ\nKỹ năng", "Nữ")]
    [InlineData("Địa chỉ: Thanh Hóa", "Thanh Hóa")]
    [InlineData("Quê quán: Nghệ An | Kỹ năng: pha chế", "Nghệ An")]
    [InlineData("Dân tộc: Mường", "Mường")]
    [InlineData("Hiện ở ngõ 5 Xuân Thủy.", "Xuân Thủy")]
    [InlineData("Nhà em tại phường Dịch Vọng.", "Dịch Vọng")]
    [InlineData("Người tham chiếu\nChị Lan - quản lý\nAnh Tú - 0987654321", "Chị Lan")]
    [InlineData("Nguyễn V. Minh", "Minh")]
    [InlineData("N.V. Minh", "Minh")]
    [InlineData("Minh N.V", "Minh")]
    [InlineData("Năm sinh 2004", "2004")]
    [InlineData("Giới tính Nam", "Nam")]
    [InlineData("Nữ - 2004", "2004")]
    [InlineData("Nữ - 2004", "Nữ")]
    [InlineData("Male | 2004", "2004")]
    [InlineData("Nam, 21 tuổi, chưa lập gia đình", "Nam")]
    [InlineData("minh.nguyen (at) sv.edu.vn", "sv.edu")]
    [InlineData("CMND 012345678", "012345678")]
    [InlineData("12 ngõ 34 Trần Thái Tông", "12")]
    [InlineData("Trần Thái Tông, Cầu Giấy", "Trần Thái Tông")]
    [InlineData("P. Dịch Vọng, Q. Cầu Giấy", "Dịch Vọng")]
    [InlineData("Địa chỉ\nThanh Hóa", "Thanh Hóa")]
    [InlineData("Quê em ở Nghệ An", "Nghệ An")]
    [InlineData("Em quê Nghệ An", "Nghệ An")]
    [InlineData("Bố: Nguyễn Văn Hùng, bác sĩ", "Hùng")]
    [InlineData("Người giới thiệu: Chị Lan", "Lan")]
    [InlineData("Tham khảo: Anh Tú, quản lý", "Anh Tú")]
    [InlineData("Minh rất mong được nhận việc", "Minh")]
    [InlineData("sincerely, Minh", "Minh")]
    [InlineData("Cảm ơn ạ.\nMinh", "Minh")]
    [InlineData("Đảng viên, dân tộc Kinh", "Kinh")]
    [InlineData("Đảng viên, dân tộc Kinh", "Đảng viên")]
    [InlineData("SE 170123", "170123")]
    [InlineData("fb: minh.official", "official")]
    [InlineData("THU: VAN MINH", "VAN MINH")]
    [InlineData("Em là nữ, chăm chỉ", "nữ")]
    [InlineData("Hà Nội, 2004", "2004")]
    [InlineData("Tình trạng: độc thân", "độc thân")]
    [InlineData("Em chưa kết hôn.", "kết hôn")]
    public void Redact_RemovesPersonalData(string text, string secret)
    {
        var redacted = CandidateTextRedactor.Redact(text, Minh);

        Assert.DoesNotContain(secret, redacted, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("IELTS 7.5, TOEIC 850, Speaking 8.0")]
    [InlineData("Điểm thi THPT môn Toán 8,8; GPA 3.6/4.0")]
    [InlineData("Rảnh thứ 2, 4, 6 từ 18:00 - 22:00, giai đoạn 01/01/2027 - 30/06/2027")]
    [InlineData("Lương cũ 25.000 - 30.000 đ/giờ, doanh thu 1.200.000.000 đồng")]
    [InlineData("Sinh viên năm 3 ngành Công nghệ thông tin, tiếng Anh giao tiếp tốt, thông minh")]
    [InlineData("Lập trình ASP.NET, Node.js, Vue.js")]
    [InlineData("Kèm Toán cho học sinh 12 tuổi trong 14 tháng")]
    [InlineData("Việt Nam, 5 năm kinh nghiệm, học sinh THCS")]
    [InlineData("Phục vụ tại Highlands Coffee số 2 cơ sở quận 1")]
    [InlineData("Văn hóa văn minh công sở")]
    [InlineData("Học viện Kỹ thuật, đạt giải Nhì cuộc thi pha chế 2025")]
    [InlineData("Mobile: Flutter, React Native")]
    [InlineData("References to API docs")]
    [InlineData("Tham chiếu dữ liệu Excel\nVLOOKUP")]
    [InlineData("Tham khảo thị trường")]
    [InlineData("Email marketing: Mailchimp")]
    [InlineData("Facebook: quản lý fanpage 12.000 người theo dõi")]
    [InlineData("Thời trang nam, 2024 là năm đầu tiên")]
    [InlineData("Quê hương là chủ đề dự án")]
    [InlineData("Sống và làm việc tại Hà Nội")]
    [InlineData("Minh bạch trong thu chi")]
    [InlineData("Công việc đòi hỏi trung thực, minh bạch")]
    [InlineData("Ca 08.00-12.00 13.30-17.30")]
    [InlineData("Người tham chiếu là tiêu chí phụ của dự án")]
    public void Redact_KeepsWhatTheCriteriaAreScoredOn(string text) =>
        Assert.Equal(text, CandidateTextRedactor.Redact(text, Minh));

    [Fact]
    public void Redact_CountsByKindAndKeepsTheSectionAfterReferences()
    {
        var counts = new Dictionary<string, int>();

        var redacted = CandidateTextRedactor.Redact(
            "Email: minh.nguyen@sv.edu.vn\nNgười tham chiếu:\nChị Lan 0987654321\nKỹ năng\nPha chế", Minh, counts);

        Assert.Contains("Kỹ năng\nPha chế", redacted);
        Assert.Equal(1, counts["email"]);
        Assert.Equal(1, counts["reference"]);
    }

    [Fact]
    public void RedactContacts_LeavesJobRequirementsAlone()
    {
        const string posting = "Cần nữ 18 - 25 tuổi, địa chỉ: quận Cầu Giấy. Liên hệ 0912345678 hoặc hr@quan.vn";

        var redacted = CandidateTextRedactor.RedactContacts(posting);

        Assert.StartsWith("Cần nữ 18 - 25 tuổi, địa chỉ: quận Cầu Giấy.", redacted);
        Assert.DoesNotContain("0912345678", redacted);
        Assert.DoesNotContain("hr@quan.vn", redacted);
    }

    [Theory]
    [InlineData("cv", "Nguyen  Van\nMinh", "name")]
    [InlineData("cv", "0 9 1 2 3 4 5 6 7 8", "phone")]
    [InlineData("cv", "x@y.com", "email")]
    [InlineData("cv", "so 12 ngo 34 tran thai tong phuong dich vong ha noi", "address")]
    [InlineData("cv", "15 * 5 * 2004", "birth")]
    [InlineData("job", "001204012345", "id")]
    public void Guard_ReportsTheKindButNeverTheValue(string where, string value, string kind)
    {
        var input = new CandidateEvaluationInput("Pha chế", where == "job" ? value : "Mô tả", [],
            [new("cv", where == "cv" ? value : "TOEIC 750")]);

        var leaks = AiPayloadPrivacyGuard.FindLeaks(input, Minh);

        Assert.Equal([kind], leaks);
    }

    [Fact]
    public void Redact_StopsAReferenceSectionAfterSixLines()
    {
        var lines = Enumerable.Range(1, 15).Select(i => $"Công việc số {i}");

        var redacted = CandidateTextRedactor.Redact("References\n" + string.Join("\n", lines), Minh);

        Assert.DoesNotContain("số 6", redacted);
        Assert.Contains("số 7", redacted);
    }

    [Theory]
    [InlineData("Đỗ An", "Phục vụ đồ ăn, dọn bàn")]
    [InlineData("Đỗ An", "do an tot nghiep")]
    [InlineData("Vũ Văn Công", "Làm công vụ sinh viên")]
    [InlineData("Lê Nam", "bán áo nam lẻ và sỉ")]
    [InlineData("Đỗ Thị Lan", "làn đó rất đông")]
    [InlineData("Phạm Văn Bán", "Ban ngày, bán xin phép; Bán rất chạy hàng")]
    public void Redact_LeavesWordsThatOnlyLookLikeTheNameWithoutAccents(string fullName, string text)
    {
        var identity = new CandidateIdentity(fullName);

        var redacted = CandidateTextRedactor.Redact(text, identity);

        Assert.Equal(text, redacted);
        Assert.Empty(AiPayloadPrivacyGuard.FindLeaks(
            new CandidateEvaluationInput("a", "b", [], [new("cv", redacted)]), identity));
    }

    [Theory]
    [InlineData("Đỗ An", "Do An")]
    [InlineData("Đỗ An", "DO AN")]
    [InlineData("Đỗ An", "đỗ an")]
    [InlineData("Lê Hòa", "Lê Hoà")]
    public void Redact_StillMasksOtherSpellingsOfTheName(string fullName, string text) =>
        Assert.Equal("[ỨNG VIÊN]", CandidateTextRedactor.Redact(text, new CandidateIdentity(fullName)));

    [Fact]
    public void Redact_EndsTheReferenceSectionAtTheNextHeading()
    {
        var redacted = CandidateTextRedactor.Redact("Người tham chiếu\nChị Lan\nNGOẠI NGỮ\nIELTS 7.5", Minh);

        Assert.DoesNotContain("Lan", redacted);
        Assert.Contains("IELTS 7.5", redacted);
    }

    [Fact]
    public void Redact_KeepsAJobTitleThatIsAlsoTheUserName() =>
        Assert.Equal("Barista 6 tháng", CandidateTextRedactor.Redact("Barista 6 tháng", new CandidateIdentity("Trần Bảo", "barista")));

    [Theory]
    [InlineData("Gioi tinh: Nu", "Nu")]
    [InlineData("Giới tính\nNữ", "Nữ")]
    [InlineData("Gioi tinh\nNu", "Nu")]
    [InlineData("Que quan: Thai Binh", "Thai Binh")]
    [InlineData("Dan toc: Tay", "Tay")]
    [InlineData("Toi la nu.", "nu")]
    [InlineData("Dan toc Kinh", "Kinh")]
    [InlineData("Que em o Thai Binh", "Thai Binh")]
    [InlineData("Doc than", "than")]
    [InlineData("Sinh năm 1999, tại Hải Dương", "Hải Dương")]
    [InlineData("Sinh ngày 30/06/1999 tại Hải Dương", "Hải Dương")]
    public void Redact_HidesPersonalValuesWrittenWithoutAccentsOrAsABirthplace(string text, string secret) =>
        Assert.DoesNotContain(secret, CandidateTextRedactor.Redact(text, new CandidateIdentity()));

    [Theory]
    [InlineData("MSSV: SE170123. GPA 3.4/4.0", "GPA 3.4/4.0", "SE170123")]
    [InlineData("MSSV: B21DCCN123. Lớp D21", "Lớp D21", "DCCN123")]
    [InlineData("MSSV: 20T1020123, GPA 3.2", "GPA 3.2", "1020123")]
    [InlineData("Ma sinh vien: HE-150123; GPA 3", "GPA 3", "150123")]
    [InlineData("CCCD: 030 204 000 555 - đã xác thực", "đã xác thực", "000 555")]
    [InlineData("Student ID: SE170123 Major: Software", "Major: Software", "SE170123")]
    public void Redact_HidesOnlyTheNumberAfterAnIdLabel(string text, string kept, string secret)
    {
        var redacted = CandidateTextRedactor.Redact(text, new CandidateIdentity());

        Assert.Contains(kept, redacted);
        Assert.DoesNotContain(secret, redacted);
    }

    [Fact]
    public void Redact_KeepsASchoolNamedLikeTheWardTheSeekerLivesIn()
    {
        var redacted = CandidateTextRedactor.Redact(
            "Đại học Bách Khoa Hà Nội\nHiện ở Bách Khoa",
            new CandidateIdentity(Address: "28 Trần Đại Nghĩa, Bách Khoa, Hai Bà Trưng, Hà Nội"));

        Assert.Contains("Đại học Bách Khoa", redacted);
        Assert.DoesNotContain("ở Bách Khoa", redacted);
    }

    [Fact]
    public void Redact_FinishesOnACraftedDocument()
    {
        var text = string.Concat(Enumerable.Repeat("a.", 10_000));

        Assert.Equal(text, CandidateTextRedactor.Redact(text, Minh));
    }

    [Fact]
    public void Redact_MasksAnEmailThatContainsTheName()
    {
        var redacted = CandidateTextRedactor.Redact("Mail: minh.nguyen@sv.edu.vn", Minh);

        Assert.DoesNotContain("sv.edu.vn", redacted);
    }

    [Fact]
    public void Guard_IgnoresAShortNameInsideAnotherWord() =>
        Assert.Empty(AiPayloadPrivacyGuard.FindLeaks(
            new CandidateEvaluationInput("Phục vụ", "Mô tả", [], [new("cv", "Keep the shop clean")]),
            new CandidateIdentity("Lê An")));

    [Fact]
    public void Guard_PassesMaskedText()
    {
        var text = CandidateTextRedactor.Redact(
            "Nguyễn Văn Minh - 0912345678 - minh.nguyen@sv.edu.vn - IELTS 7.5 - 6 tháng pha chế", Minh);

        Assert.Empty(AiPayloadPrivacyGuard.FindLeaks(
            new CandidateEvaluationInput("Pha chế", "Mô tả", [], [new("cv", text)]), Minh));
    }
}
