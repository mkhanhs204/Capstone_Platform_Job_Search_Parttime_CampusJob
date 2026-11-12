using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Self-declared profile content; never a verified shift or reputation event.</summary>
public class JobSeekerWorkExperience : BaseEntity<long>
{
    public const int RoleMaxLength = 150;
    public const int OrganizationMaxLength = 200;
    public const int RecurringShiftMaxLength = 500;
    public const int DescriptionMaxLength = 2000;
    public const int MaxEvidenceCount = 3;
    public ICollection<JobSeekerWorkExperienceEvidence> Evidence { get; set; } = new List<JobSeekerWorkExperienceEvidence>();

    public string JobSeekerId { get; set; } = null!;
    public string Role { get; private set; } = null!;
    public string Organization { get; private set; } = null!;
    public EmploymentType EmploymentType { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsCurrent { get; private set; }
    // Display text only. It does not create busy slots or participate in shift conflict detection.
    public string? RecurringShift { get; private set; }
    public string? Description { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public Guid Version { get; private set; }
    public JobSeeker JobSeeker { get; set; } = null!;

    public static JobSeekerWorkExperience Create(string owner, string role, string organization,
        EmploymentType employmentType, DateOnly startDate, DateOnly? endDate, bool isCurrent,
        string? recurringShift, string? description, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        var experience = new JobSeekerWorkExperience { JobSeekerId = owner, CreatedAtUtc = DatabaseTimestamp(utcNow) };
        experience.Update(role, organization, employmentType, startDate, endDate, isCurrent, recurringShift, description, utcNow);
        return experience;
    }

    public void Update(string role, string organization, EmploymentType employmentType,
        DateOnly startDate, DateOnly? endDate, bool isCurrent, string? recurringShift, string? description, DateTime utcNow)
    {
        var normalizedRole = Normalize(role);
        var normalizedOrganization = Normalize(organization);
        var normalizedShift = Normalize(recurringShift);
        var normalizedDescription = Normalize(description);
        if (normalizedRole is null || normalizedRole.Length > RoleMaxLength ||
            normalizedOrganization is null || normalizedOrganization.Length > OrganizationMaxLength)
            throw new ArgumentException("A valid role and organization are required.");
        if (!Enum.IsDefined(employmentType)) throw new ArgumentOutOfRangeException(nameof(employmentType));
        if (startDate == default || (isCurrent && endDate.HasValue) ||
            (!isCurrent && (!endDate.HasValue || endDate.Value < startDate)))
            throw new ArgumentException("The work experience period is invalid.");
        if (normalizedShift?.Length > RecurringShiftMaxLength || normalizedDescription?.Length > DescriptionMaxLength)
            throw new ArgumentException("Work experience text exceeds the allowed length.");

        Role = normalizedRole;
        Organization = normalizedOrganization;
        EmploymentType = employmentType;
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        RecurringShift = normalizedShift;
        Description = normalizedDescription;
        UpdatedAtUtc = DatabaseTimestamp(utcNow);
        Version = Guid.NewGuid();
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public void TouchEvidence(DateTime utcNow)
    {
        UpdatedAtUtc = DatabaseTimestamp(utcNow);
        Version = Guid.NewGuid();
    }
    private static DateTime DatabaseTimestamp(DateTime utcNow) =>
        new(utcNow.Ticks - utcNow.Ticks % 10, DateTimeKind.Utc);
}
