using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting
{
    public class UpdateJobPostingHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IRecruiterRepository _recruiterRepository;
        private readonly ILocationService _locationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly UpdateJobPostingValidator _validator;
        private readonly AnalyzeJobHandler _analyzeJobHandler;
        public UpdateJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IRecruiterRepository recruiterRepository,
        ILocationService locationService,
        IUnitOfWork unitOfWork,
        UpdateJobPostingValidator validator,
        AnalyzeJobHandler analyzeJobHandler)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _recruiterRepository = recruiterRepository;
            _locationService = locationService;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeJobHandler = analyzeJobHandler;
        }

        public async Task<Result<RecruiterJobDetailDto>> HandleAsync(UpdateJobPostingCommand command, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            _validator.Validate(command);

            // Tai Job kem Shift, Application, Skill, Criteria
            var job = await _jobRepository.GetWithDetailsByIdAsync(command.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);

            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            // Chi cho phep chinh sua Job kji dang trang thai DRAFT hoac OPEN
            if (job.Status is JobStatus.Closed or JobStatus.Expired)
                throw new AppException(ErrorCode.JobStatusNotEditable);

            if (job.CategoryId != command.CategoryId)
            {
                var categoryExists = await _jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken);
                if (!categoryExists)
                    throw new AppException(ErrorCode.CategoryNotFound);
            }

            if (command.RequiredSkills is { Count: > 0 })
            {
                var skillIds = command.RequiredSkills.Select(s => s.SkillId).ToList();
                var allSkillsExist = await _jobRepository.AllSkillsExistAsync(skillIds, cancellationToken);
                if (!allSkillsExist)
                    throw new AppException(ErrorCode.SkillNotFound);
            }

            var previousCriteria = job.JobCandidateCriteria.Select(criterion =>
                (criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired)).ToHashSet();

            // Xy ly dong bo danh sach ca lam
            var nowUtc = DateTime.UtcNow;
            var existingShiftsById = job.JobTimeSlots.ToDictionary(s => s.Id);
            var incomingShiftIds = command.Shifts
                .Where(s => s.Id.HasValue)
                .Select(s => s.Id!.Value)
                .ToHashSet();

            // Kiem tra cac ca cu bi xoa khoi request
            var shiftsToRemovw = job.JobTimeSlots
                .Where(s => !incomingShiftIds.Contains(s.Id))
                .ToList();

            foreach (var removeShift in shiftsToRemovw)
            {
                if (removeShift.Applications.Count > 0)
                    throw new AppException(ErrorCode.AppliedShiftCannotBeDeleted);

                job.JobTimeSlots.Remove(removeShift);
            }

            // Cap nhat ca cu hoac them moi ca chua co id
            foreach (var shiftInput in command.Shifts)
            {
                if (shiftInput.Id.HasValue)
                {
                    if (!existingShiftsById.TryGetValue(shiftInput.Id.Value, out var existingShift))
                    {
                        throw new AppException(ErrorCode.JobShiftNotFound);
                    }
                    bool hasApplications = existingShift.Applications.Count > 0;
                    if (hasApplications)
                    {
                        // Neu ca da co ung vien khong doi WorkDate, EndDate, StartDate
                        if (existingShift.WorkDate != shiftInput.WorkDate ||
                            existingShift.StartTime != shiftInput.StartTime ||
                            existingShift.EndTime != shiftInput.EndTime)
                        {
                            throw new AppException(ErrorCode.AppliedShiftTimeCannotBeChanged);
                        }
                        // Khong giam Vacancies xuong thap hon so vi tri CONFIRMED + OFFERED
                        var reservedCount = existingShift.Applications.Count(a =>a.Status == ApplicationStatus.Confirmed ||a.Status == ApplicationStatus.Completed ||
                            (a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc)));
                        if (shiftInput.Vacancies < reservedCount)
                            throw new AppException(ErrorCode.ShiftVacanciesBelowReservedCount);
                    }

                    existingShift.WorkDate = shiftInput.WorkDate;
                    existingShift.StartTime = shiftInput.StartTime;
                    existingShift.EndTime = shiftInput.EndTime;
                    existingShift.Vacancies = shiftInput.Vacancies;
                }
                else
                {
                    job.JobTimeSlots.Add(new JobTimeSlot
                    {
                        JobId = job.Id,
                        WorkDate = shiftInput.WorkDate,
                        StartTime = shiftInput.StartTime,
                        EndTime = shiftInput.EndTime,
                        Vacancies = shiftInput.Vacancies
                    });
                }
            }

            // Xu ly tieu chi AI
            var incomingCriteria = command.CandidateCriteria ?? new List<UpdateJobCriterionInput>();
            bool jobHasApplications = job.Applications.Count > 0;

            if (jobHasApplications)
            {
                // Khi co ung vien khong sua , xoa tieu chi AI
                var existingCriteriaById = job.JobCandidateCriteria.ToDictionary(c => c.Id);
                var incomingExistingIds = incomingCriteria
                    .Where(c => c.Id.HasValue)
                    .Select(c => c.Id!.Value)
                    .ToHashSet();

                if (incomingExistingIds.Count != existingCriteriaById.Count || !existingCriteriaById.Keys.All(id => incomingExistingIds.Contains(id)))
                {
                    throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);
                }

                foreach (var cInput in incomingCriteria)
                {
                    if (!cInput.Id.HasValue)
                        throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);
                    var existingCriterion = existingCriteriaById[cInput.Id.Value];
                    if (!string.Equals(existingCriterion.CriterionName, cInput.CriterionName.Trim(), StringComparison.Ordinal) ||
                        !string.Equals(existingCriterion.CriterionValue, cInput.CriterionValue.Trim(), StringComparison.Ordinal) ||
                        existingCriterion.IsRequired != cInput.IsRequired)
                    {
                        throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);
                    }
                }
            }
            else
            {
                // Chua co ung vien nop don cho phep cap nhat tieu chi AI
                job.JobCandidateCriteria.Clear();
                foreach (var cInput in incomingCriteria)
                {
                    job.JobCandidateCriteria.Add(new JobCandidateCriterion { JobId = job.Id, CriterionName = cInput.CriterionName.Trim(), CriterionValue = cInput.CriterionValue.Trim(), IsRequired = cInput.IsRequired });
                }
            }

            // Cap nhat danh sach Ky nang yeu cau
            job.JobRequiredSkills.Clear();
            if (command.RequiredSkills is { Count: > 0 })
            {
                foreach (var skillInput in command.RequiredSkills)
                {
                    job.JobRequiredSkills.Add(new JobRequiredSkill
                    {
                        JobId = job.Id,
                        SkillId = skillInput.SkillId,
                        MinimumLevel = skillInput.MinimumLevel
                    });
                }
            }

            // Kiem tra xem noi dung van ban co thay doi khong de kich hoat AI Re-moderation
            var newTitle = command.Title.Trim();
            var newDescription = command.Description.Trim();
            var newRequirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim();
            var newAddress = command.Address.Trim();
            bool contentChanged =
                !string.Equals(job.Title, newTitle, StringComparison.Ordinal) ||
                !string.Equals(job.Description, newDescription, StringComparison.Ordinal) ||
                !string.Equals(job.Requirements, newRequirements, StringComparison.Ordinal) ||
                !string.Equals(job.Address, newAddress, StringComparison.Ordinal) ||
                job.Salary != command.Salary ||
                !previousCriteria.SetEquals(job.JobCandidateCriteria.Select(criterion =>
                    (criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired)));

            // Cap nhat toa do neu truyen moi hoac doi Address
            if (command.Latitude.HasValue && command.Longitude.HasValue)
            {
                job.Location = new Point(command.Longitude.Value, command.Latitude.Value) { SRID = 4326 };
            }
            else if (!string.Equals(job.Address, newAddress, StringComparison.Ordinal))
            {
                var geocoded = await _locationService.GeocodeAddressAsync(newAddress, cancellationToken);
                if (geocoded is null)
                    throw new AppException(ErrorCode.GeocodingFailed);
                job.Location = new Point(geocoded.Value.Longitude, geocoded.Value.Latitude) { SRID = 4326 };
            }

            bool publishingFromDraft = job.Status == JobStatus.Draft && command.PublishNow;
            job.CategoryId = command.CategoryId;
            job.Title = newTitle;
            job.Description = newDescription;
            job.Requirements = newRequirements;
            job.Address = newAddress;
            job.Salary = command.Salary;
            job.ExpiredAtUtc = command.ExpiredAtUtc;

            if ((job.Status == JobStatus.Open || publishingFromDraft)
                && (contentChanged || publishingFromDraft
                    || job.AiModerationStatus == JobAiModerationStatus.Pending))
            {
                var result = await _analyzeJobHandler.HandleAsync(
                    JobAiModeration.CreateCommand(job), recruiterId, cancellationToken);
                JobAiModeration.ApplyResult(job, result.Value);
            }
            else if (job.Status == JobStatus.Draft && contentChanged)
            {
                job.AiModerationStatus = JobAiModerationStatus.Pending;
                job.AiConfidenceScore = null;
                job.AiModerationResultJson = null;
                job.ManagerModerationStatus = JobManagerModerationStatus.NotRequired;
            }

            // Complete moderation before opening the transaction and consuming publication quota.
            await _unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
            try
            {
                await _jobRepository.ValidateShiftChangesForUpdateAsync(job, nowUtc, cancellationToken);
                if (publishingFromDraft)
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
                    job.Status = JobStatus.Open;
                    job.Urgent = command.Urgent;
                    await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                    {
                        RecruiterId = recruiterId,
                        JobId = job.Id,
                        QuotaType = command.Urgent
                            ? RecruiterQuotaLedgerQuotaType.Urgent
                            : RecruiterQuotaLedgerQuotaType.Normal,
                        QuantityChange = -1,
                        Reason = RecruiterQuotaLedgerReason.JobPosted,
                        CreatedAtUtc = nowUtc
                    }, cancellationToken);
                }
                else if (job.Status == JobStatus.Draft)
                {
                    // Cho phep doi tu tin thuong va gap qua lai neu o trang thai DRAFT
                    job.Urgent = command.Urgent;
                }
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                
                var updatedJob = await _jobRepository.GetWithDetailsByIdAsync(job.Id, cancellationToken) ?? job;
                return Result<RecruiterJobDetailDto>.Success(GetRecruiterJobDetailHandler.MapToDetailDto(updatedJob));
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw;
            }
        }
    }
}
