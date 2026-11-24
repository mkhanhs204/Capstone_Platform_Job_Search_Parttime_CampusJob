using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterQuotaLedgerReason
{
    [EnumMember(Value = "PACKAGE_PURCHASE")]
    PackagePurchase = 0,
    [EnumMember(Value = "JOB_POSTED")]
    JobPosted = 1,
    [EnumMember(Value = "PACKAGE_EXPIRED")]
    PackageExpired = 2,
    [EnumMember(Value = "JOB_REJECTED_REFUND")]
    JobRejectedRefund = 3
}
