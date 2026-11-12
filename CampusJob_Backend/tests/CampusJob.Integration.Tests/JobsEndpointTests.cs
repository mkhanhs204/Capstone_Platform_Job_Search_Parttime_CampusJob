using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetJobsList;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using NetTopologySuite.Geometries;
using Xunit;

namespace CampusJob.Integration.Tests;

public class JobsEndpointTests
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);

    [Fact]
    public async Task JobsController_GetJobs_ShouldReturnOkWithPaginatedResult()
    {
        // Arrange
        var fakeRepo = new FakeJobRepo();
        fakeRepo.Jobs.Add(CreateJob(1, "Barista Part-time", 32000m, true));
        var handler = new GetJobsListHandler(fakeRepo, new FakeUser());
        var controller = new JobsController(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, handler, null!, null!, null!);

        var query = new GetJobsListQuery(Keyword: "Barista");

        // Act
        var actionResult = await controller.GetJobs(query);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var paginated = Assert.IsType<PaginatedResult<JobSummaryDto>>(okResult.Value);
        Assert.Equal(1, paginated.TotalCount);
        Assert.Equal("Barista Part-time", paginated.Items.First().Title);
    }

    [Fact]
    public async Task JobsController_GetJobs_ShouldSupportEmptyQueryAndReturnResults()
    {
        // Arrange
        var fakeRepo = new FakeJobRepo();
        fakeRepo.Jobs.Add(CreateJob(1, "Pha che quan 3", 30000m, false));
        fakeRepo.Jobs.Add(CreateJob(2, "Phuc vu ca sang", 35000m, true));
        var handler = new GetJobsListHandler(fakeRepo, new FakeUser());
        var controller = new JobsController(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, handler, null!, null!, null!);

        // Act
        var actionResult = await controller.GetJobs(new GetJobsListQuery());

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var paginated = Assert.IsType<PaginatedResult<JobSummaryDto>>(okResult.Value);
        Assert.Equal(2, paginated.TotalCount);
        Assert.Equal(2, paginated.Items.Count);
    }

    private static Job CreateJob(long id, string title, decimal salary, bool urgent)
    {
        return new Job
        {
            Id = id,
            Title = title,
            Description = "Description",
            Requirements = "Requirements",
            Urgent = urgent,
            Address = "86 Cao Thang, Q3, TP.HCM",
            Location = GeoFactory.CreatePoint(new Coordinate(106.6800, 10.7721)),
            Salary = salary,
            Status = JobStatus.Open,
            IsHidden = false,
            AiModerationStatus = JobAiModerationStatus.Approved,
            ManagerModerationStatus = JobManagerModerationStatus.Approved,
            CreatedAtUtc = DateTime.UtcNow,
            CategoryId = 1,
            Category = new Category { Id = 1, Name = "F&B" },
            RecruiterId = "rec-1",
            Recruiter = new Recruiter
            {
                Id = "rec-1",
                CompanyName = "Coffee Corp",
                CompanyAddress = "Address",
                LogoUrl = "https://example.com/logo.png"
            },
            JobTimeSlots = new List<JobTimeSlot>
            {
                new()
                {
                    Id = id * 10,
                    JobId = id,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2,
                    Applications = new List<CampusJob.Domain.Entities.Application>()
                }
            }
        };
    }

    private sealed class FakeUser : ICurrentUser
    {
        public string? UserId => null;
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => false;
    }

    private sealed class FakeJobRepo : IJobRepository
    {
        public List<Job> Jobs { get; } = new();

        public Task<IReadOnlyList<Job>> SearchActiveJobsAsync(JobSearchCriteriaDto criteria, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<Job>>(Jobs);
        }

        public Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new HashSet<long>());
        }

        public Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default) => Task.FromResult<Job?>(null);
        public Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Jobs);
        public Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(new List<Job>());
        public Task AddAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(Job job, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
