namespace CampusJob.Domain.Entities;

/// <summary>
/// Maps to shift_pairs. Hai đơn ứng tuyển của cùng một ứng viên được ghép thành hai ca trong ngày.
/// Không lưu ngày, thứ hay tọa độ: mọi thứ tính lại từ hai đơn.
/// </summary>
public class ShiftPair
{
    public long Id { get; set; }
    public string JobSeekerId { get; set; } = string.Empty;
    public long PrimaryApplicationId { get; set; }
    public long SecondaryApplicationId { get; set; }
    public int RestMinutes { get; set; } = 15;
    public bool SecondaryReminderEnabled { get; set; }
    public DateTime? PrimaryLeaveAtUtc { get; set; }
    public DateTime? SecondaryLeaveAtUtc { get; set; }
    public DateTime? PrimaryOutcomeNotifiedAtUtc { get; set; }
    public DateTime? SecondaryOutcomeNotifiedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public JobSeeker JobSeeker { get; set; } = null!;
    public Application PrimaryApplication { get; set; } = null!;
    public Application SecondaryApplication { get; set; } = null!;
}
