namespace CampusJob.Application.Features.Analytics.DTOs;

public sealed record AnalyticsOverviewDto(DateOnly From, DateOnly To, long JobsCreated, long ReportsCreated);
