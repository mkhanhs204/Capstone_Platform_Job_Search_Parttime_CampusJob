using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterQuotaLedgerReason
{
    [EnumMember(Value = "PACKAGE_PURCHASE")]
    PackagePurchase = 0,
    [EnumMember(Value = "JOB_POSTED")]
    JobPosted = 1
}
