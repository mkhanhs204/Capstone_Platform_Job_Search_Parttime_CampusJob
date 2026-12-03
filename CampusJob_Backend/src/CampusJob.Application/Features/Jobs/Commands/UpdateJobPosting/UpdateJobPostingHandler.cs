using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobDiscovery;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Application.Features.Moderation;
using CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;
using CampusJob.Application.Features.Moderation.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting
{
    public class UpdateJobPostingHandler
    {
        private readonly IModerationNotificationService? _moderationNotifications;
        private readonly INotificationOutboxRepository? _notificationOutboxRepository;
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IRecruiterRepository _recruiterRepository;
        private readonly ILocationService _locationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly UpdateJobPostingValidator _validator;
        private readonly AnalyzeJobHandler _analyzeJobHandler;
        private readonly IContentModerationPolicyRepository? _moderationPolicies;
        private readonly ILogger<UpdateJobPostingHandler>? _logger;
        private readonly IAdminAreaResolver? _adminAreaResolver;
        private readonly ISystemAudit? _audit;
        public UpdateJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IRecruiterRepository recruiterRepository,
        ILocationService locationService,
        IUnitOfWork unitOfWork,
        UpdateJobPostingValidator validator,
        AnalyzeJobHandler analyzeJobHandler,
        IModerationNotificationService? moderationNotifications = null,
        ILogger<UpdateJobPostingHandler>? logger = null,
        INotificationOutboxRepository? notificationOutboxRepository = null,
        IContentModerationPolicyRepository? moderationPolicies = null,
        IAdminAreaResolver? adminAreaResolver = null,
        ISystemAudit? audit = null)
        {
            _moderationNotifications = moderationNotifications;
            _notificationOutboxRepository = notificationOutboxRepository;
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _recruiterRepository = recruiterRepository;
            _locationService = locationService;
            _unitOfWork = unitOfWork;
            _validator = validator;
            _analyzeJobHandler = analyzeJobHandler;
            _moderationPolicies = moderationPolicies;
            _logger = logger;
            _adminAreaResolver = adminAreaResolver;
            _audit = audit;
        }

        public async Task<Result<RecruiterJobDetailDto>> HandleAsync(UpdateJobPostingCommand command, CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            _validator.ValidateCommonFields(command);

            // Tai Job kem Shift, Application, Criteria
            var job = await _jobRepository.GetWithDetailsByIdAsync(command.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);

            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            var previousModerationStatus = job.ManagerModerationStatus;
            var previousAiStatus = job.AiModerationStatus;

            // Chi cho phep chinh sua Job khi dang trang thai DRAFT hoac OPEN (chua qua han va khong bi tu choi kiem duyet)
            var isExpiredByTime = job.Status == JobStatus.Open
                && job.ExpiredAtUtc.HasValue
                && job.ExpiredAtUtc.Value <= DateTime.UtcNow;
            if (job.Status is JobStatus.Closed or JobStatus.Expired
                || isExpiredByTime
                || job.ManagerModerationStatus == JobManagerModerationStatus.Rejected
                || job.AiModerationStatus == JobAiModerationStatus.Rejected)
                throw new AppException(ErrorCode.JobStatusNotEditable);

            // Tin OPEN da co ung vien nop don thi khoa toan bo chinh sua (tru khi Manager yeu cau Can chinh sua)
            if (job.Status == JobStatus.Open
                && job.Applications.Count > 0
                && job.ManagerModerationStatus != JobManagerModerationStatus.ChangesRequested)
            {
                throw new AppException(ErrorCode.AppliedJobCannotBeModified);
            }

            bool publishingFromDraft = job.Status == JobStatus.Draft && command.PublishNow;
            if (publishingFromDraft)
            {
                var recruiter = await _recruiterRepository.GetByIdAsync(recruiterId, cancellationToken);
                if (recruiter?.HasContactMethod() != true)
                    throw new AppException(ErrorCode.RecruiterContactMethodRequired);
                if (!recruiter.HasCompletePublishingProfile())
                    throw new AppException(ErrorCode.RecruiterProfileIncomplete);
            }

            var newTitle = command.Title.Trim();
            var newDescription = command.Description.Trim();
            var newRequirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim();
            var newAddress = command.IsRemote && string.IsNullOrWhiteSpace(command.Address)
                ? "Làm việc trực tuyến (Online)"
                : command.Address.Trim();

            bool jobHasApplications = job.Applications.Count > 0;
            bool isRestrictedChangesRequested = job.Status == JobStatus.Open
                && jobHasApplications
                && previousModerationStatus == JobManagerModerationStatus.ChangesRequested;

            if (isRestrictedChangesRequested)
            {
                // Khi Manager yeu cau sua tin da co ung vien, khoa toan bo core terms (ca lam, han nop, luong, dia diem...).
                // Xac nhan core terms khong doi va bo qua check han nop/ca cu phai nam o tuong lai de tranh deadlock.
                EnsureAppliedJobCoreTermsUnchanged(job, command, newAddress);
            }
            else
            {
                bool allowJobTypeChange = job.Status == JobStatus.Draft;
                _validator.ValidateForStoredJobType(command, job.JobType, allowJobTypeChange);

                if (job.Status == JobStatus.Open)
                {
                    var lifetimeErrors = new Dictionary<string, string[]>();
                    var lifetimeRef = job.CreatedAtUtc;
                    JobPostingValidationRules.ValidateMaxJobLifetime(command.ExpiredAtUtc, lifetimeRef, lifetimeErrors);
                    if (lifetimeErrors.Count > 0)
                        throw new ValidationException(lifetimeErrors);
                }

                if (allowJobTypeChange && command.JobType.HasValue && command.JobType.Value != job.JobType)
                {
                    job.JobTimeSlots.Clear();
                    job.RecurringShifts.Clear();
                    job.Vacancies = 1;
                    job.Deadline = null;
                    job.JobType = command.JobType.Value;
                }
            }

            if (job.CategoryId != command.CategoryId)
            {
                var categoryExists = await _jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken);
                if (!categoryExists)
                    throw new AppException(ErrorCode.CategoryNotFound);
            }

            var previousCriteria = job.JobCandidateCriteria.Select(criterion =>
                (criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired)).ToHashSet();

            // Xy ly dong bo danh sach ca lam
            var nowUtc = DateTime.UtcNow;

            if (job.JobType == JobType.SpecificShift)
            {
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
            }
            else if (job.JobType == JobType.RecurringParttime)
            {
                var existingRecurringById = job.RecurringShifts.ToDictionary(r => r.Id);
                var incomingRecurringIds = command.RecurringShifts
                    .Where(r => r.Id.HasValue)
                    .Select(r => r.Id!.Value)
                    .ToHashSet();

                var recurringToRemove = job.RecurringShifts
                    .Where(r => !incomingRecurringIds.Contains(r.Id))
                    .ToList();

                foreach (var removeRec in recurringToRemove)
                {
                    if (removeRec.Applications.Count > 0)
                        throw new AppException(ErrorCode.AppliedShiftCannotBeDeleted);

                    job.RecurringShifts.Remove(removeRec);
                }

                foreach (var recInput in command.RecurringShifts)
                {
                    if (recInput.Id.HasValue)
                    {
                        if (!existingRecurringById.TryGetValue(recInput.Id.Value, out var existingRec))
                            throw new AppException(ErrorCode.JobShiftNotFound);

                        bool hasApps = existingRec.Applications.Count > 0;
                        if (hasApps)
                        {
                            if (existingRec.StartTime != recInput.StartTime ||
                                existingRec.EndTime != recInput.EndTime ||
                                existingRec.StartDate != recInput.StartDate ||
                                existingRec.EndDate != recInput.EndDate ||
                                JobPostingValidationRules.NormalizeRecurringDays(existingRec.DaysOfWeek) != JobPostingValidationRules.NormalizeRecurringDays(recInput.DaysOfWeek))
                            {
                                throw new AppException(ErrorCode.AppliedShiftTimeCannotBeChanged);
                            }

                            var reservedCount = existingRec.Applications.Count(a => a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed ||
                                (a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc)));
                            if (recInput.Vacancies < reservedCount)
                                throw new AppException(ErrorCode.ShiftVacanciesBelowReservedCount);
                        }

                        existingRec.ShiftName = !string.IsNullOrWhiteSpace(recInput.ShiftName)
                            ? recInput.ShiftName.Trim()
                            : JobPostingValidationRules.GenerateDefaultShiftName(recInput.StartTime, recInput.EndTime);
                        existingRec.DaysOfWeek = JobPostingValidationRules.NormalizeRecurringDays(recInput.DaysOfWeek);
                        existingRec.StartTime = recInput.StartTime;
                        existingRec.EndTime = recInput.EndTime;
                        existingRec.StartDate = recInput.StartDate;
                        existingRec.EndDate = recInput.EndDate;
                        existingRec.Vacancies = recInput.Vacancies;
                    }
                    else
                    {
                        job.RecurringShifts.Add(new JobRecurringShift
                        {
                            JobId = job.Id,
                            ShiftName = !string.IsNullOrWhiteSpace(recInput.ShiftName)
                                ? recInput.ShiftName.Trim()
                                : JobPostingValidationRules.GenerateDefaultShiftName(recInput.StartTime, recInput.EndTime),
                            DaysOfWeek = JobPostingValidationRules.NormalizeRecurringDays(recInput.DaysOfWeek),
                            StartTime = recInput.StartTime,
                            EndTime = recInput.EndTime,
                            StartDate = recInput.StartDate,
                            EndDate = recInput.EndDate,
                            Vacancies = recInput.Vacancies
                        });
                    }
                }
            }

            // Xu ly tieu chi AI
            var incomingCriteria = command.CandidateCriteria ?? new List<UpdateJobCriterionInput>();

            if (jobHasApplications)
            {
                // Khi co ung vien khong cho phep sua bo tieu chi AI (BR-23)
                var incomingTuples = incomingCriteria
                    .Select(c => (c.Id, c.CriterionName, c.CriterionValue, c.IsRequired))
                    .ToList();

                if (JobCriteriaRules.HasCriteriaChanged(job.JobCandidateCriteria, incomingTuples))
                {
                    throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);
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
            // Kiem tra xem noi dung van ban co thay doi khong de kich hoat AI Re-moderation
            bool textContentChanged =
                !string.Equals(job.Title, newTitle, StringComparison.Ordinal) ||
                !string.Equals(job.Description, newDescription, StringComparison.Ordinal) ||
                !string.Equals(job.Requirements, newRequirements, StringComparison.Ordinal);
            bool contentChanged =
                textContentChanged ||
                !string.Equals(job.Address, newAddress, StringComparison.Ordinal) ||
                job.Salary != command.Salary ||
                job.SalaryType != command.SalaryType ||
                !previousCriteria.SetEquals(job.JobCandidateCriteria.Select(criterion =>
                    (criterion.CriterionName, criterion.CriterionValue, criterion.IsRequired)));

            // BR-JMAP-01: Chi cap nhat toa do va LocationSource khi vi tri thuc su thay doi hoac LocationOrigin khac Unchanged.
            // Neu chi sua luong / mo ta / ca lam ma giu nguyen vi tri (LocationOrigin == Unchanged), BAO TOAN LocationSource cu!
            bool coordsProvided = command.Latitude.HasValue && command.Longitude.HasValue;
            bool coordsChanged = coordsProvided &&
                (job.Location is null ||
                 Math.Abs(job.Location.Y - command.Latitude!.Value) > 1e-6 ||
                 Math.Abs(job.Location.X - command.Longitude!.Value) > 1e-6);
            bool addressChanged = !string.Equals(job.Address, newAddress, StringComparison.Ordinal);
            bool remoteChanged = job.IsRemote != command.IsRemote;
            bool explicitOriginChanged = command.LocationOrigin != JobLocationOrigin.Unchanged;

            if (command.IsRemote)
            {
                if (coordsProvided)
                {
                    job.Location = new Point(command.Longitude!.Value, command.Latitude!.Value) { SRID = 4326 };
                }
                else
                {
                    job.Location ??= new Point(105.5253, 21.0134) { SRID = 4326 };
                }

                if (remoteChanged || explicitOriginChanged)
                {
                    job.LocationSource = JobLocationSource.FallbackCoordinate;
                    job.LocationConfirmedAtUtc = null;
                    job.ProvinceCode = null;
                    job.WardCode = null;
                    job.LegacyDistrictCode = null;
                    job.AreaResolvedBy = JobAreaResolutionSource.Unresolved;
                }
            }
            else if (coordsChanged || addressChanged || remoteChanged || explicitOriginChanged)
            {
                string? oldFormattedAddress = null;
                // P1-1: Khi địa chỉ thay đổi mà tọa độ vẫn giống cũ (coordsChanged == false),
                // chỉ chấp nhận tọa độ gửi lên nếu NTD xác nhận ghim trực tiếp trên bản đồ (RecruiterConfirmedPin).
                // Tránh lưu lại tọa độ cũ của quận trước dưới nhãn GeocodedAddress cho địa chỉ mới.
                bool canAcceptProvidedCoords = coordsProvided &&
                    (!addressChanged || coordsChanged || command.LocationOrigin == JobLocationOrigin.RecruiterConfirmedPin);

                if (canAcceptProvidedCoords)
                {
                    var nextLat = command.Latitude!.Value;
                    var nextLng = command.Longitude!.Value;
                    job.Location = new Point(nextLng, nextLat) { SRID = 4326 };

                    if (command.IsGeocodeFallback ||
                        command.LocationOrigin == JobLocationOrigin.FallbackCoordinate ||
                        JobDiscoveryLocationRules.IsKnownFallbackForAddress(nextLat, nextLng, newAddress))
                    {
                        job.LocationSource = JobLocationSource.FallbackCoordinate;
                        job.LocationConfirmedAtUtc = null;
                    }
                    else if (command.LocationOrigin == JobLocationOrigin.RecruiterConfirmedPin)
                    {
                        job.LocationSource = JobLocationSource.RecruiterConfirmedPin;
                        job.LocationConfirmedAtUtc = nowUtc;
                    }
                    else
                    {
                        job.LocationSource = JobLocationSource.GeocodedAddress;
                        job.LocationConfirmedAtUtc = null;
                    }
                }
                else
                {
                    var detailed = await _locationService.GeocodeAddressDetailedAsync(newAddress, cancellationToken);
                    if (detailed is not null)
                    {
                        job.Location = new Point(detailed.Longitude, detailed.Latitude) { SRID = 4326 };
                        oldFormattedAddress = detailed.OldFormattedAddress;
                        job.LocationSource = detailed.IsFallback || JobDiscoveryLocationRules.IsKnownFallbackForAddress(detailed.Latitude, detailed.Longitude, newAddress)
                            ? JobLocationSource.FallbackCoordinate
                            : JobLocationSource.GeocodedAddress;
                        job.LocationConfirmedAtUtc = null;
                    }
                    else
                    {
                        var geocoded = await _locationService.GeocodeAddressAsync(newAddress, cancellationToken);
                        if (geocoded is null)
                            throw new AppException(ErrorCode.GeocodingFailed);
                        job.Location = new Point(geocoded.Value.Longitude, geocoded.Value.Latitude) { SRID = 4326 };
                        job.LocationSource = JobDiscoveryLocationRules.IsKnownFallbackForAddress(geocoded.Value.Latitude, geocoded.Value.Longitude, newAddress)
                            ? JobLocationSource.FallbackCoordinate
                            : JobLocationSource.GeocodedAddress;
                        job.LocationConfirmedAtUtc = null;
                    }
                }

                if (job.LocationSource == JobLocationSource.FallbackCoordinate)
                {
                    job.ProvinceCode = null;
                    job.WardCode = null;
                    job.LegacyDistrictCode = null;
                    job.AreaResolvedBy = JobAreaResolutionSource.Unresolved;
                }
                else if (_adminAreaResolver is not null && job.Location is not null)
                {
                    var resolved = await _adminAreaResolver.ResolveJobAreaAsync(
                        job.Location.Y,
                        job.Location.X,
                        newAddress,
                        oldFormattedAddress,
                        cancellationToken);
                    job.ProvinceCode = resolved.ProvinceCode;
                    job.WardCode = resolved.WardCode;
                    job.LegacyDistrictCode = resolved.LegacyDistrictCode;
                    job.AreaResolvedBy = resolved.ResolvedBy;
                }
            }

            job.CategoryId = command.CategoryId;
            job.Title = newTitle;
            job.Description = newDescription;
            job.Requirements = newRequirements;
            job.Address = newAddress;
            job.Salary = command.Salary;
            job.SalaryType = command.SalaryType;
            if (!isRestrictedChangesRequested)
            {
                job.ExpiredAtUtc = command.ExpiredAtUtc;
                if (job.JobType == JobType.ProjectDeadline)
                {
                    job.Vacancies = command.Vacancies;
                    job.Deadline = command.Deadline;
                }
            }
            job.IsRemote = command.IsRemote;

            bool heldForPendingCoverImage = (job.Status == JobStatus.Open || publishingFromDraft)
                && (command.HasPendingCoverImage || (command.HasPendingCoverRemoval && !string.IsNullOrWhiteSpace(job.CoverImageUrl)))
                && previousModerationStatus != JobManagerModerationStatus.ChangesRequested;
            AiModerationFailureInfo? geminiFailure = null;

            if (job.Status == JobStatus.Open && previousModerationStatus == JobManagerModerationStatus.ChangesRequested)
            {
                // Tin bị yêu cầu chỉnh sửa khi nhà tuyển dụng sửa & gửi lại KHÔNG chạy qua AI nữa,
                // chuyển thẳng về hàng chờ Pending để Manager tự kiểm duyệt.
                job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
            }
            else if (heldForPendingCoverImage)
            {
                // Giữ tin lại (chưa công khai) chờ bước tải/xóa ảnh bìa để AI kiểm duyệt đồng thời cả văn bản lẫn ảnh bìa mới nhất.
                JobAiModeration.HoldPendingCoverModeration(job);
            }
            else if ((job.Status == JobStatus.Open || publishingFromDraft)
                && (contentChanged || publishingFromDraft
                    || previousAiStatus is JobAiModerationStatus.Pending or JobAiModerationStatus.Flagged
                    || previousModerationStatus == JobManagerModerationStatus.Pending))
            {
                bool wasAiHeld = previousAiStatus is JobAiModerationStatus.Pending or JobAiModerationStatus.Flagged;
                try
                {
                    var result = await _analyzeJobHandler.HandleAsync(
                        JobAiModeration.CreateCommand(job), recruiterId, cancellationToken);
                    if (result.Value.Status == AiAnalysisStatus.Failed)
                    {
                        geminiFailure = AiModerationFailureDiagnostics.FromFailedResult(result.Value);
                        JobAiModeration.HoldModerationUnavailableForManager(
                            job,
                            AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure),
                            geminiFailure.ErrorCode);
                    }
                    else
                    {
                        await JobAiModeration.ApplyResultAsync(
                            job,
                            result.Value,
                            _moderationPolicies,
                            cancellationToken,
                            clearPendingHoldOnClean: wasAiHeld && previousModerationStatus != JobManagerModerationStatus.ChangesRequested,
                            convertBlockedToFlagged: true,
                            hideOnFindings: true);

                        // Chỉ giữ lại hàng đợi Pending nếu tin đang chờ duyệt thủ công từ trước mà KHÔNG phải do AI gắn cờ/tạm giữ
                        if (!wasAiHeld
                            && previousModerationStatus == JobManagerModerationStatus.Pending
                            && job.AiModerationStatus != JobAiModerationStatus.Rejected
                            && job.ManagerModerationStatus != JobManagerModerationStatus.Rejected)
                        {
                            job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
                        }
                    }
                }
                catch (AppException ex) when (ex.ErrorCode == ErrorCode.AiModerationUnavailable)
                {
                    geminiFailure = AiModerationFailureDiagnostics.Describe(ex);
                    JobAiModeration.HoldModerationUnavailableForManager(
                        job,
                        AiModerationFailureDiagnostics.BuildManagerJobFallbackSummary(geminiFailure),
                        geminiFailure.ErrorCode);
                }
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
                if (job.Status == JobStatus.Open
                    && !jobHasApplications
                    && previousModerationStatus != JobManagerModerationStatus.ChangesRequested
                    && await _jobRepository.HasApplicationsForJobForUpdateAsync(job.Id, cancellationToken))
                {
                    throw new AppException(ErrorCode.AppliedJobCannotBeModified);
                }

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
                    job.CreatedAtUtc = nowUtc;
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

                if (job.Status == JobStatus.Open && job.FeaturedScore <= 0 && JobPublicationRules.IsPublic(job, nowUtc))
                {
                    var recruiterProfile = await _recruiterRepository.GetByIdAsync(recruiterId, cancellationToken);
                    var isVerifiedRecruiter = recruiterProfile?.IsVerified ?? job.Recruiter?.IsVerified ?? false;
                    job.FeaturedScore = FeaturedJobScoring.Compute(
                        new FeaturedJobScoringInput(
                            job.Urgent,
                            job.CreatedAtUtc == default ? nowUtc : job.CreatedAtUtc,
                            ValidApplicationCount: 0,
                            SaveCount: 0,
                            ViewCount: job.ViewCount,
                            HasAvailableShift: job.JobType switch
                            {
                                JobType.RecurringParttime => job.RecurringShifts.Count > 0,
                                JobType.ProjectDeadline => true,
                                _ => job.JobTimeSlots.Count > 0
                            },
                            RecruiterIsVerified: isVerifiedRecruiter,
                            ConfirmedReportCount: 0,
                            PendingReportCount: 0),
                        nowUtc,
                        new FeaturedJobScoringWeights());
                    job.FeaturedScoreUpdatedAtUtc = nowUtc;
                }

                if (jobHasApplications && textContentChanged && _notificationOutboxRepository is not null)
                {
                    await EnqueueApplicantJobUpdatedNotificationsAsync(
                        _notificationOutboxRepository, job, newTitle, nowUtc, cancellationToken);
                }

                await _unitOfWork.CommitTransactionAsync(cancellationToken);
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw;
            }

            bool wasUnderModerationReview = previousModerationStatus is JobManagerModerationStatus.ChangesRequested
                or JobManagerModerationStatus.Pending
                or JobManagerModerationStatus.Rejected;

            if (!heldForPendingCoverImage && _moderationNotifications is not null)
            {
                try
                {
                    if (wasUnderModerationReview)
                    {
                        // Quản lý đang theo dõi/xử lý tin này, cần thông báo ngay khi NTD cập nhật lại tin
                        await _moderationNotifications.NotifyManagersJobUpdatedByRecruiterAsync(
                            job.Id, job.Title, job.AiModerationStatus, job.ManagerModerationStatus, previousModerationStatus, cancellationToken);
                    }
                    else if (previousModerationStatus != JobManagerModerationStatus.Pending
                        && job.ManagerModerationStatus == JobManagerModerationStatus.Pending)
                    {
                        await _moderationNotifications.NotifyManagersPendingJobAsync(job.Id, job.Title, cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Failed to dispatch moderation notifications for Job {JobId}.", job.Id);
                }
            }

            if (geminiFailure is not null)
            {
                await AiModerationFailureDiagnostics.LogAndNotifyAsync(
                    _audit,
                    _moderationNotifications,
                    "JOB",
                    job.Id,
                    job.Title,
                    publishingFromDraft ? "PublishDraftJobPosting" : "UpdateJobPosting",
                    recruiterId,
                    geminiFailure,
                    cancellationToken);
            }

            var updatedJob = await _jobRepository.GetWithDetailsByIdAsync(job.Id, cancellationToken) ?? job;
            var moderation = await GetRecruiterJobDetailHandler.ResolveModerationContextAsync(
                _jobRepository, updatedJob, cancellationToken);
            return Result<RecruiterJobDetailDto>.Success(GetRecruiterJobDetailHandler.MapToDetailDto(updatedJob, moderation));
        }

        private static void EnsureAppliedJobCoreTermsUnchanged(
            Job job,
            UpdateJobPostingCommand command,
            string newAddress)
        {
            if (job.CategoryId != command.CategoryId
                || job.Salary != command.Salary
                || job.SalaryType != command.SalaryType
                || job.IsRemote != command.IsRemote
                || !string.Equals(job.Address, newAddress, StringComparison.Ordinal)
                || TruncateToMinuteUtc(job.ExpiredAtUtc) != TruncateToMinuteUtc(command.ExpiredAtUtc))
            {
                throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);
            }

            if (job.JobType == JobType.ProjectDeadline)
            {
                if (job.Vacancies != command.Vacancies
                    || TruncateToMinuteUtc(job.Deadline) != TruncateToMinuteUtc(command.Deadline))
                {
                    throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);
                }
            }
            else if (job.JobType == JobType.SpecificShift)
            {
                if (command.Shifts.Count != job.JobTimeSlots.Count || command.Shifts.Any(s => !s.Id.HasValue))
                    throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);

                var existingById = job.JobTimeSlots.ToDictionary(s => s.Id);
                foreach (var shift in command.Shifts)
                {
                    if (!existingById.TryGetValue(shift.Id!.Value, out var existing)
                        || existing.WorkDate != shift.WorkDate
                        || existing.StartTime != shift.StartTime
                        || existing.EndTime != shift.EndTime
                        || existing.Vacancies != shift.Vacancies)
                    {
                        throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);
                    }
                }
            }
            else if (job.JobType == JobType.RecurringParttime)
            {
                if (command.RecurringShifts.Count != job.RecurringShifts.Count || command.RecurringShifts.Any(r => !r.Id.HasValue))
                    throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);

                var existingById = job.RecurringShifts.ToDictionary(r => r.Id);
                foreach (var rec in command.RecurringShifts)
                {
                    if (!existingById.TryGetValue(rec.Id!.Value, out var existing)
                        || existing.StartDate != rec.StartDate
                        || existing.EndDate != rec.EndDate
                        || existing.StartTime != rec.StartTime
                        || existing.EndTime != rec.EndTime
                        || existing.Vacancies != rec.Vacancies
                        || JobPostingValidationRules.NormalizeRecurringDays(existing.DaysOfWeek)
                            != JobPostingValidationRules.NormalizeRecurringDays(rec.DaysOfWeek))
                    {
                        throw new AppException(ErrorCode.AppliedJobCoreTermsCannotBeModified);
                    }
                }
            }
        }

        private static DateTime? TruncateToMinuteUtc(DateTime? value)
        {
            if (value is null)
                return null;

            var utc = value.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                : value.Value.ToUniversalTime();

            return new DateTime(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, 0, DateTimeKind.Utc);
        }

        private static async Task EnqueueApplicantJobUpdatedNotificationsAsync(
            INotificationOutboxRepository outboxRepository,
            Job job,
            string newTitle,
            DateTime nowUtc,
            CancellationToken cancellationToken)
        {
            var activeApplications = job.Applications
                .Where(a => a.Status is ApplicationStatus.Pending or ApplicationStatus.Offered or ApplicationStatus.Confirmed
                    && !string.IsNullOrWhiteSpace(a.JobSeekerId)
                    && !string.Equals(a.JobSeekerId, job.RecruiterId, StringComparison.OrdinalIgnoreCase))
                .GroupBy(a => a.JobSeekerId)
                .Select(g => g.OrderBy(a => a.Id).First())
                .ToList();

            if (activeApplications.Count == 0)
                return;

            const string notificationType = "JOB_POSTING_UPDATED";
            const string title = "Tin tuyển dụng bạn đã ứng tuyển vừa được cập nhật";
            var content = $"Nhà tuyển dụng vừa cập nhật tiêu đề/mô tả của công việc \"{newTitle}\". Vui lòng kiểm tra lại chi tiết tin tuyển dụng.";

            foreach (var app in activeApplications)
            {
                var notification = new Notification
                {
                    UserId = app.JobSeekerId,
                    NotificationType = notificationType,
                    Title = title,
                    Content = content,
                    CreatedAtUtc = nowUtc
                };

                var outbox = new NotificationOutbox
                {
                    EventKey = $"job-updated:{job.Id}:{nowUtc.Ticks}:app:{app.Id}",
                    EventType = notificationType,
                    RecipientUserId = app.JobSeekerId,
                    ApplicationId = app.Id,
                    CreatedAtUtc = nowUtc,
                    Payload = JsonSerializer.Serialize(new
                    {
                        jobId = job.Id,
                        applicationId = app.Id,
                        jobTitle = newTitle,
                        updatedAtUtc = nowUtc
                    })
                };

                await outboxRepository.AddAsync(notification, outbox, cancellationToken);
            }
        }
    }
}
