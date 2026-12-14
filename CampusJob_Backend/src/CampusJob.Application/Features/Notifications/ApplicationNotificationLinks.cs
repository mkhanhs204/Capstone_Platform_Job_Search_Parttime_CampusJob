namespace CampusJob.Application.Features.Notifications;

internal static class ApplicationNotificationLinks
{
    public static string Offer(long id) => $"/applications?tab=offers&applicationId={id}";
    public static string ApplicationDetail(long id) => $"/applications?tab=applied&applicationId={id}";
    public static string Candidate(long jobId, long id) => $"/r/candidate/{jobId}/{id}";
}
