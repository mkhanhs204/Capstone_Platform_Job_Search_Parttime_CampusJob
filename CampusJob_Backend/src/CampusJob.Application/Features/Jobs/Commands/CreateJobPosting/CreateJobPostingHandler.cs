using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetTopologySuite.Geometries;
using System.ComponentModel.Design;
using RTools_NTS.Util;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System.Linq.Expressions;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ILocationService _locationService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly CreateJobPostingValidator _validator;

    public CreateJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IRecruiterRepository recruiterRepository,
        ILocationService locationService,
        IUnitOfWork unitOfWork,
        CreateJobPostingValidator validator)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _recruiterRepository = recruiterRepository;
        _locationService = locationService;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<long>> HandleAsync(CreateJobPostingCommand command, CancellationToken cancellationToken = default)
    {
        // Xac thuc nguoi dung la Rectuiter
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // Validate du lieu dau vao
        _validator.Validate(command);

        // Kiem tra ho so recruiter co ton tai trong he thong hay khong
        var recruiterExists = await _recruiterRepository.ExistsAsync(recruiterId, cancellationToken);
        if (!recruiterExists)
            throw new AppException(ErrorCode.RecruiterProfileNotFound);

        // Kiem tra CategoryId  co ton tai trong db hay khong
        var categoryExists = await _jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken);
        if (!categoryExists)
            throw new AppException(ErrorCode.CategoryNotFound);

        // Kiem tra danh sach SkillId co ton tai trong db hay khong
        if (command.RequiredSkills is { Count: > 0 })
        {
            var skillIds = command.RequiredSkills.Select(s => s.SkillId).ToList();
            var allSkillsExist = await _jobRepository.AllSkillsExistAsync(skillIds, cancellationToken);
            if (!allSkillsExist)
                throw new AppException(ErrorCode.SkillNotFound);
        }

        // Xac dinh toa do (SRID 4326)
        double latitude;
        double longitude;
        if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            latitude = command.Latitude.Value;
            longitude = command.Longitude.Value;
        } else
        {
            var geocoded = await _locationService.GeocodeAddressAsync(command.Address.Trim(), cancellationToken);
            if (geocoded is null)
                throw new AppException(ErrorCode.GeocodingFailed);
            latitude = geocoded.Value.Latitude;
            longitude = geocoded.Value.Longitude;
        }

        var locationPoint = new Point(longitude, latitude) { SRID = 4326 };

        // Mo Transaction de dam bao Job, Shifts, RequiredSkills, CandidateCriteria , tru Quota duoc tao thanh cong
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (command.PublishNow)
            {
                var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(recruiterId, cancellationToken);
                if (command.Urgent)
                {
                    if (quota is null || quota.UrgentPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientUrgentQuota);
                    quota.UrgentPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }
                else
                {
                    if (quota is null || quota.NormalPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientNormalQuota);
                    quota.NormalPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }
            }
            var nowUtc = DateTime.UtcNow;
            var job = new Job
            {
                RecruiterId = recruiterId,
                CategoryId = command.CategoryId,
                Title = command.Title.Trim(),
                Description = command.Description.Trim(),
                Requirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim(),
                Urgent = command.Urgent,
                Address = command.Address.Trim(),
                Location = locationPoint,
                Salary = command.Salary,
                Status = command.PublishNow ? JobStatus.Open : JobStatus.Draft,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Pending,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                CreatedAtUtc = nowUtc,
                ExpiredAtUtc = command.ExpiredAtUtc,
                JobTimeSlots = command.Shifts.Select(s => new JobTimeSlot
                {
                    WorkDate = s.WorkDate,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Vacancies = s.Vacancies
                }).ToList(),
                JobRequiredSkills = command.RequiredSkills?.Select(s => new JobRequiredSkill
                {
                    SkillId = s.SkillId,
                    MinimumLevel = s.MinimumLevel
                }).ToList() ?? new List<JobRequiredSkill>(),
                JobCandidateCriteria = command.CandidateCriteria?.Select(c => new JobCandidateCriterion
                {
                    CriterionName = c.CriterionName.Trim(),
                    CriterionValue = c.CriterionValue.Trim(),
                    IsRequired = c.IsRequired
                }).ToList() ?? new List<JobCandidateCriterion>()
            };

            await _jobRepository.AddAsync(job, cancellationToken);

            // Luu xuong db de nhan job.Id
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Neu PublishNow == true, -1 vao RecruiterQuotaLedger gan voi job.Id vua sinh
            if (command.PublishNow)
            {
                var ledgerEntry = new RecruiterQuotaLedger
                {
                    RecruiterId = recruiterId,
                    JobId = job.Id,
                    QuotaType = command.Urgent ? RecruiterQuotaLedgerQuotaType.Urgent : RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = -1,
                    Reason = RecruiterQuotaLedgerReason.JobPosted,
                    CreatedAtUtc = nowUtc
                };
                await _recruiterRepository.AddQuotaLedgerAsync(ledgerEntry, cancellationToken);
            }
                //Commit Transaction
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<long>.Success(job.Id);
            }
            catch
            {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
            }
    }
}



    