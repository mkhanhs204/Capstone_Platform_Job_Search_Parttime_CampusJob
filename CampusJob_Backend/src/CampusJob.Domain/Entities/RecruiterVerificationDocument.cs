using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

public class RecruiterVerificationDocument : BaseEntity<long>
{
    public long VerificationRequestId { get; set; }
    public RecruiterVerificationDocumentType DocumentType { get; set; }
    public string StorageReference { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }

    public RecruiterVerificationRequest VerificationRequest { get; set; } = null!;
}
