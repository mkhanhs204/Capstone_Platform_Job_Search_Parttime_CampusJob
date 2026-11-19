import 'job_model.dart';

String _normalizeStatusUpper(dynamic val, {List<String>? enumOrder, String fallback = 'PENDING'}) {
  if (val == null) return fallback;
  if (val is int && enumOrder != null && val >= 0 && val < enumOrder.length) {
    return enumOrder[val];
  }
  return val.toString().trim().toUpperCase();
}

String _normalizeJobStatus(dynamic val) {
  return _normalizeStatusUpper(
    val,
    enumOrder: ['DRAFT', 'OPEN', 'CLOSED', 'EXPIRED'],
    fallback: 'OPEN',
  );
}

String _normalizeAppStatus(dynamic val) {
  return _normalizeStatusUpper(
    val,
    enumOrder: [
      'PENDING',
      'OFFERED',
      'CONFIRMED',
      'DECLINED',
      'OFFER_EXPIRED',
      'CANCELLED_CONFLICT',
      'REJECTED',
      'WITHDRAWN',
      'COMPLETED',
      'NO_SHOW',
    ],
    fallback: 'PENDING',
  );
}

class RecruiterProfileDto {
  final String id;
  final String companyName;
  final String? companyAddress;
  final String? description;
  final String? logoUrl;
  final String? websiteUrl;
  final bool isVerified;
  final String? employerType;
  final String verificationStatus;
  final String? verifiedEmployerType;
  final String? verifiedBadgeLabel;
  final String? verifiedTaxCode;
  final String? citizenIdMasked;
  final String? verifiedFullName;
  final String? cccdExpiryDate;
  final double? faceMatchScore;
  final String? verifiedAtUtc;
  final String? privacyConsentAtUtc;

  RecruiterProfileDto({
    required this.id,
    required this.companyName,
    this.companyAddress,
    this.description,
    this.logoUrl,
    this.websiteUrl,
    this.isVerified = false,
    this.employerType,
    this.verificationStatus = 'UNVERIFIED',
    this.verifiedEmployerType,
    this.verifiedBadgeLabel,
    this.verifiedTaxCode,
    this.citizenIdMasked,
    this.verifiedFullName,
    this.cccdExpiryDate,
    this.faceMatchScore,
    this.verifiedAtUtc,
    this.privacyConsentAtUtc,
  });

  factory RecruiterProfileDto.fromJson(Map<String, dynamic> json) {
    final isVer = json['isVerified'] as bool? ?? false;
    return RecruiterProfileDto(
      id: (json['id'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAddress: json['companyAddress'] as String?,
      description: json['description'] as String?,
      logoUrl: json['logoUrl'] as String?,
      websiteUrl: json['websiteUrl'] as String?,
      isVerified: isVer,
      employerType: json['employerType'] as String?,
      verificationStatus: (json['verificationStatus'] as String?)
              ?.trim()
              .toUpperCase() ??
          (isVer ? 'VERIFIED' : 'UNVERIFIED'),
      verifiedEmployerType: json['verifiedEmployerType'] as String?,
      verifiedBadgeLabel: json['verifiedBadgeLabel'] as String?,
      verifiedTaxCode: json['verifiedTaxCode'] as String?,
      citizenIdMasked: json['citizenIdMasked'] as String?,
      verifiedFullName: json['verifiedFullName'] as String?,
      cccdExpiryDate: json['cccdExpiryDate'] as String?,
      faceMatchScore: (json['faceMatchScore'] as num?)?.toDouble(),
      verifiedAtUtc: json['verifiedAtUtc'] as String?,
      privacyConsentAtUtc: json['privacyConsentAtUtc'] as String?,
    );
  }
}

class RecruiterVerificationDocumentDto {
  final int id;
  final String documentType;
  final String originalFileName;
  final String contentType;
  final int fileSizeBytes;
  final String uploadedAtUtc;

  RecruiterVerificationDocumentDto({
    required this.id,
    required this.documentType,
    required this.originalFileName,
    required this.contentType,
    required this.fileSizeBytes,
    required this.uploadedAtUtc,
  });

  factory RecruiterVerificationDocumentDto.fromJson(Map<String, dynamic> json) {
    return RecruiterVerificationDocumentDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      documentType: (json['documentType'] ?? 'OTHER_PROOF').toString(),
      originalFileName: (json['originalFileName'] ?? '').toString(),
      contentType: (json['contentType'] ?? '').toString(),
      fileSizeBytes: (json['fileSizeBytes'] as num?)?.toInt() ?? 0,
      uploadedAtUtc: (json['uploadedAtUtc'] ?? '').toString(),
    );
  }
}

class RecruiterVerificationRequestDto {
  final int id;
  final String employerType;
  final String status;
  final String? badgeLabel;
  final String contactPersonName;
  final String contactPersonRole;
  final String contactPhone;
  final String contactEmail;
  final String workplaceAddress;
  final String? relationToJob;
  final String? recruitmentPurpose;
  final String? socialProfileUrl;
  final String? storeName;
  final String? ownerOrManagerName;
  final String? householdTaxCode;
  final String? storefrontPublicUrl;
  final String? legalCompanyName;
  final String? brandName;
  final String? enterpriseTaxCode;
  final String? registeredHeadquartersAddress;
  final String? legalRepresentativeName;
  final String? companyWebsiteUrl;
  final String submittedAtUtc;
  final String? reviewedAtUtc;
  final String? reviewNotes;
  final String? rejectionReason;
  final List<RecruiterVerificationDocumentDto> documents;

  RecruiterVerificationRequestDto({
    required this.id,
    required this.employerType,
    required this.status,
    this.badgeLabel,
    this.contactPersonName = '',
    this.contactPersonRole = '',
    this.contactPhone = '',
    this.contactEmail = '',
    this.workplaceAddress = '',
    this.relationToJob,
    this.recruitmentPurpose,
    this.socialProfileUrl,
    this.storeName,
    this.ownerOrManagerName,
    this.householdTaxCode,
    this.storefrontPublicUrl,
    this.legalCompanyName,
    this.brandName,
    this.enterpriseTaxCode,
    this.registeredHeadquartersAddress,
    this.legalRepresentativeName,
    this.companyWebsiteUrl,
    this.submittedAtUtc = '',
    this.reviewedAtUtc,
    this.reviewNotes,
    this.rejectionReason,
    this.documents = const [],
  });

  factory RecruiterVerificationRequestDto.fromJson(Map<String, dynamic> json) {
    final docs = (json['documents'] as List<dynamic>? ?? [])
        .whereType<Map<String, dynamic>>()
        .map(RecruiterVerificationDocumentDto.fromJson)
        .toList();
    return RecruiterVerificationRequestDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      employerType: (json['employerType'] ?? 'INDIVIDUAL').toString(),
      status: (json['status'] ?? 'UNVERIFIED').toString().toUpperCase(),
      badgeLabel: json['badgeLabel'] as String?,
      contactPersonName: (json['contactPersonName'] ?? '').toString(),
      contactPersonRole: (json['contactPersonRole'] ?? '').toString(),
      contactPhone: (json['contactPhone'] ?? '').toString(),
      contactEmail: (json['contactEmail'] ?? '').toString(),
      workplaceAddress: (json['workplaceAddress'] ?? '').toString(),
      relationToJob: json['relationToJob'] as String?,
      recruitmentPurpose: json['recruitmentPurpose'] as String?,
      socialProfileUrl: json['socialProfileUrl'] as String?,
      storeName: json['storeName'] as String?,
      ownerOrManagerName: json['ownerOrManagerName'] as String?,
      householdTaxCode: json['householdTaxCode'] as String?,
      storefrontPublicUrl: json['storefrontPublicUrl'] as String?,
      legalCompanyName: json['legalCompanyName'] as String?,
      brandName: json['brandName'] as String?,
      enterpriseTaxCode: json['enterpriseTaxCode'] as String?,
      registeredHeadquartersAddress:
          json['registeredHeadquartersAddress'] as String?,
      legalRepresentativeName: json['legalRepresentativeName'] as String?,
      companyWebsiteUrl: json['companyWebsiteUrl'] as String?,
      submittedAtUtc: (json['submittedAtUtc'] ?? '').toString(),
      reviewedAtUtc: json['reviewedAtUtc'] as String?,
      reviewNotes: json['reviewNotes'] as String?,
      rejectionReason: json['rejectionReason'] as String?,
      documents: docs,
    );
  }
}

class RecruiterVerificationSummaryDto {
  final bool isVerified;
  final String? employerType;
  final String verificationStatus;
  final String? verifiedEmployerType;
  final String? verifiedBadgeLabel;
  final String? verifiedTaxCode;
  final String? verifiedAtUtc;
  final RecruiterVerificationRequestDto? latestRequest;
  final List<RecruiterVerificationRequestDto> history;

  RecruiterVerificationSummaryDto({
    this.isVerified = false,
    this.employerType,
    this.verificationStatus = 'UNVERIFIED',
    this.verifiedEmployerType,
    this.verifiedBadgeLabel,
    this.verifiedTaxCode,
    this.verifiedAtUtc,
    this.latestRequest,
    this.history = const [],
  });

  factory RecruiterVerificationSummaryDto.fromJson(Map<String, dynamic> json) {
    final hist = (json['history'] as List<dynamic>? ?? [])
        .whereType<Map<String, dynamic>>()
        .map(RecruiterVerificationRequestDto.fromJson)
        .toList();
    return RecruiterVerificationSummaryDto(
      isVerified: json['isVerified'] as bool? ?? false,
      employerType: json['employerType'] as String?,
      verificationStatus:
          (json['verificationStatus'] ?? 'UNVERIFIED').toString().toUpperCase(),
      verifiedEmployerType: json['verifiedEmployerType'] as String?,
      verifiedBadgeLabel: json['verifiedBadgeLabel'] as String?,
      verifiedTaxCode: json['verifiedTaxCode'] as String?,
      verifiedAtUtc: json['verifiedAtUtc'] as String?,
      latestRequest: json['latestRequest'] is Map<String, dynamic>
          ? RecruiterVerificationRequestDto.fromJson(
              json['latestRequest'] as Map<String, dynamic>)
          : null,
      history: hist,
    );
  }
}

class RecruiterQuotaDto {
  final String recruiterId;
  final int normalPostsRemaining;
  final int urgentPostsRemaining;

  RecruiterQuotaDto({
    this.recruiterId = '',
    this.normalPostsRemaining = 0,
    this.urgentPostsRemaining = 0,
  });

  factory RecruiterQuotaDto.fromJson(Map<String, dynamic> json) {
    return RecruiterQuotaDto(
      recruiterId: (json['recruiterId'] ?? '').toString(),
      normalPostsRemaining: (json['normalPostsRemaining'] as num?)?.toInt() ?? 0,
      urgentPostsRemaining: (json['urgentPostsRemaining'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterPendingCandidatePreviewDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final String jobSeekerId;
  final String fullName;
  final String? avatarUrl;
  final String appliedAtUtc;
  final String? aiScreeningStatus;
  final int matchedCriteriaCount;
  final int totalCriteriaCount;

  RecruiterPendingCandidatePreviewDto({
    required this.applicationId,
    required this.jobId,
    required this.jobTitle,
    required this.jobSeekerId,
    required this.fullName,
    this.avatarUrl,
    required this.appliedAtUtc,
    this.aiScreeningStatus,
    this.matchedCriteriaCount = 0,
    this.totalCriteriaCount = 0,
  });

  factory RecruiterPendingCandidatePreviewDto.fromJson(
      Map<String, dynamic> json) {
    return RecruiterPendingCandidatePreviewDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      fullName: (json['fullName'] ?? '').toString(),
      avatarUrl: json['avatarUrl'] as String?,
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      aiScreeningStatus: json['aiScreeningStatus']?.toString(),
      matchedCriteriaCount:
          (json['matchedCriteriaCount'] as num?)?.toInt() ?? 0,
      totalCriteriaCount: (json['totalCriteriaCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterRecentJobDto {
  final int id;
  final String title;
  final String status;
  final String createdAtUtc;
  final int totalApplications;
  final int shiftsCount;

  RecruiterRecentJobDto({
    required this.id,
    required this.title,
    required this.status,
    required this.createdAtUtc,
    this.totalApplications = 0,
    this.shiftsCount = 0,
  });

  factory RecruiterRecentJobDto.fromJson(Map<String, dynamic> json) {
    return RecruiterRecentJobDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      status: _normalizeJobStatus(json['statusName'] ?? json['status']),
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
      totalApplications: (json['totalApplications'] as num?)?.toInt() ?? 0,
      shiftsCount: (json['shiftsCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterDashboardDto {
  final int openJobsCount;
  final int totalJobsCount;
  final int pendingApplicationsCount;
  final int offeredApplicationsCount;
  final int confirmedApplicationsCount;
  final int completedApplicationsCount;
  final int rejectedApplicationsCount;
  final int totalApplicationsCount;
  final RecruiterQuotaDto quota;
  final List<RecruiterPendingCandidatePreviewDto> recentPendingCandidates;
  final List<RecruiterRecentJobDto> recentJobs;

  RecruiterDashboardDto({
    required this.openJobsCount,
    required this.totalJobsCount,
    required this.pendingApplicationsCount,
    required this.offeredApplicationsCount,
    required this.confirmedApplicationsCount,
    required this.completedApplicationsCount,
    required this.rejectedApplicationsCount,
    required this.totalApplicationsCount,
    required this.quota,
    required this.recentPendingCandidates,
    required this.recentJobs,
  });

  factory RecruiterDashboardDto.fromJson(Map<String, dynamic> json) {
    return RecruiterDashboardDto(
      openJobsCount: (json['openJobsCount'] as num?)?.toInt() ?? 0,
      totalJobsCount: (json['totalJobsCount'] as num?)?.toInt() ?? 0,
      pendingApplicationsCount:
          (json['pendingApplicationsCount'] as num?)?.toInt() ?? 0,
      offeredApplicationsCount:
          (json['offeredApplicationsCount'] as num?)?.toInt() ?? 0,
      confirmedApplicationsCount:
          (json['confirmedApplicationsCount'] as num?)?.toInt() ?? 0,
      completedApplicationsCount:
          (json['completedApplicationsCount'] as num?)?.toInt() ?? 0,
      rejectedApplicationsCount:
          (json['rejectedApplicationsCount'] as num?)?.toInt() ?? 0,
      totalApplicationsCount:
          (json['totalApplicationsCount'] as num?)?.toInt() ?? 0,
      quota: RecruiterQuotaDto.fromJson(
          json['quota'] as Map<String, dynamic>? ?? {}),
      recentPendingCandidates: (json['recentPendingCandidates'] as List<dynamic>?)
              ?.map((e) => RecruiterPendingCandidatePreviewDto.fromJson(
                  e as Map<String, dynamic>))
              .toList() ??
          [],
      recentJobs: (json['recentJobs'] as List<dynamic>?)
              ?.map((e) =>
                  RecruiterRecentJobDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
    );
  }
}

class RecruiterJobSummaryDto {
  final int id;
  final int categoryId;
  final String categoryName;
  final String title;
  final String? coverImageUrl;
  final bool urgent;
  final String address;
  final num? salary;
  final String? salaryType;
  final String status;
  final bool isHidden;
  final String aiModerationStatus;
  final String managerModerationStatus;
  final String createdAtUtc;
  final int totalShifts;
  final int totalRecurringShifts;
  final int totalVacancies;
  final int totalConfirmed;
  final int totalApplications;
  final int jobType;
  final bool isRemote;
  final String? deadline;

  RecruiterJobSummaryDto({
    required this.id,
    required this.categoryId,
    required this.categoryName,
    required this.title,
    this.coverImageUrl,
    required this.urgent,
    required this.address,
    this.salary,
    this.salaryType,
    required this.status,
    this.isHidden = false,
    this.aiModerationStatus = 'PENDING',
    this.managerModerationStatus = 'PENDING',
    required this.createdAtUtc,
    this.totalShifts = 0,
    this.totalRecurringShifts = 0,
    this.totalVacancies = 0,
    this.totalConfirmed = 0,
    this.totalApplications = 0,
    this.jobType = 1,
    this.isRemote = false,
    this.deadline,
  });

  factory RecruiterJobSummaryDto.fromJson(Map<String, dynamic> json) {
    return RecruiterJobSummaryDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      categoryId: (json['categoryId'] as num?)?.toInt() ?? 0,
      categoryName: (json['categoryName'] ?? 'Khác').toString(),
      title: (json['title'] ?? '').toString(),
      coverImageUrl: json['coverImageUrl'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      address: (json['address'] ?? '').toString(),
      salary: json['salary'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      status: _normalizeJobStatus(json['status']),
      isHidden: json['isHidden'] as bool? ?? false,
      aiModerationStatus: _normalizeStatusUpper(
        json['aiModerationStatus'],
        enumOrder: ['PENDING', 'APPROVED', 'FLAGGED', 'REJECTED'],
        fallback: 'PENDING',
      ),
      managerModerationStatus: _normalizeStatusUpper(
        json['managerModerationStatus'],
        enumOrder: [
          'NOT_REQUIRED',
          'PENDING',
          'APPROVED',
          'REJECTED',
          'CHANGES_REQUESTED',
        ],
        fallback: 'NOT_REQUIRED',
      ),
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
      totalShifts: (json['totalShifts'] as num?)?.toInt() ?? 0,
      totalRecurringShifts:
          (json['totalRecurringShifts'] as num?)?.toInt() ?? 0,
      totalVacancies: (json['totalVacancies'] as num?)?.toInt() ?? 0,
      totalConfirmed: (json['totalConfirmed'] as num?)?.toInt() ?? 0,
      totalApplications: (json['totalApplications'] as num?)?.toInt() ?? 0,
      jobType: parseJobTypeInt(json['jobType']),
      isRemote: json['isRemote'] as bool? ?? false,
      deadline: json['deadline'] as String?,
    );
  }
}

class RecruiterJobShiftDetailDto {
  final int id;
  final String workDate;
  final String startTime;
  final String endTime;
  final int vacancies;
  final int totalApplications;
  final int confirmedCount;
  final int activeOfferedCount;

  RecruiterJobShiftDetailDto({
    required this.id,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    required this.vacancies,
    this.totalApplications = 0,
    this.confirmedCount = 0,
    this.activeOfferedCount = 0,
  });

  factory RecruiterJobShiftDetailDto.fromJson(Map<String, dynamic> json) {
    return RecruiterJobShiftDetailDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      vacancies: (json['vacancies'] as num?)?.toInt() ?? 0,
      totalApplications: (json['totalApplications'] as num?)?.toInt() ?? 0,
      confirmedCount: (json['confirmedCount'] as num?)?.toInt() ?? 0,
      activeOfferedCount: (json['activeOfferedCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterJobDetailDto {
  final int id;
  final int categoryId;
  final String categoryName;
  final String title;
  final String? coverImageUrl;
  final String description;
  final String? requirements;
  final bool urgent;
  final String address;
  final num? salary;
  final String? salaryType;
  final String status;
  final bool isHidden;
  final String aiModerationStatus;
  final String managerModerationStatus;
  final String? moderationReason;
  final String createdAtUtc;
  final String? expiredAtUtc;
  final int jobType;
  final int vacancies;
  final String? deadline;
  final bool isRemote;
  final int totalApplications;
  final int totalConfirmed;
  final List<RecruiterJobShiftDetailDto> shifts;
  final List<JobRecurringShiftDto> recurringShifts;
  final List<JobCriterionDto> candidateCriteria;

  RecruiterJobDetailDto({
    required this.id,
    required this.categoryId,
    required this.categoryName,
    required this.title,
    this.coverImageUrl,
    required this.description,
    this.requirements,
    required this.urgent,
    required this.address,
    this.salary,
    this.salaryType,
    required this.status,
    this.isHidden = false,
    this.aiModerationStatus = 'PENDING',
    this.managerModerationStatus = 'NOT_REQUIRED',
    this.moderationReason,
    required this.createdAtUtc,
    this.expiredAtUtc,
    this.jobType = 1,
    this.vacancies = 1,
    this.deadline,
    this.isRemote = false,
    this.totalApplications = 0,
    this.totalConfirmed = 0,
    this.shifts = const [],
    this.recurringShifts = const [],
    this.candidateCriteria = const [],
  });

  factory RecruiterJobDetailDto.fromJson(Map<String, dynamic> json) {
    return RecruiterJobDetailDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      categoryId: (json['categoryId'] as num?)?.toInt() ?? 0,
      categoryName: (json['categoryName'] ?? 'Khác').toString(),
      title: (json['title'] ?? '').toString(),
      coverImageUrl: json['coverImageUrl'] as String?,
      description: (json['description'] ?? '').toString(),
      requirements: json['requirements'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      address: (json['address'] ?? '').toString(),
      salary: json['salary'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      status: _normalizeJobStatus(json['status']),
      isHidden: json['isHidden'] as bool? ?? false,
      aiModerationStatus: _normalizeStatusUpper(
        json['aiModerationStatus'],
        enumOrder: ['PENDING', 'APPROVED', 'FLAGGED', 'REJECTED'],
        fallback: 'PENDING',
      ),
      managerModerationStatus: _normalizeStatusUpper(
        json['managerModerationStatus'],
        enumOrder: [
          'NOT_REQUIRED',
          'PENDING',
          'APPROVED',
          'REJECTED',
          'CHANGES_REQUESTED',
        ],
        fallback: 'NOT_REQUIRED',
      ),
      moderationReason: json['moderationReason'] as String?,
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
      expiredAtUtc: json['expiredAtUtc'] as String?,
      jobType: parseJobTypeInt(json['jobType']),
      vacancies: (json['vacancies'] as num?)?.toInt() ?? 1,
      deadline: json['deadline'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
      totalApplications: (json['totalApplications'] as num?)?.toInt() ?? 0,
      totalConfirmed: (json['totalConfirmed'] as num?)?.toInt() ?? 0,
      shifts: (json['shifts'] as List<dynamic>?)
              ?.map((e) =>
                  RecruiterJobShiftDetailDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      recurringShifts: (json['recurringShifts'] as List<dynamic>?)
              ?.map(
                  (e) => JobRecurringShiftDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      candidateCriteria: (json['candidateCriteria'] as List<dynamic>?)
              ?.map((e) => JobCriterionDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
    );
  }
}

class CandidateCriterionEvalDto {
  final int criterionId;
  final String criterionName;
  final String matchStatus;
  final bool isRequired;
  final String? aiReason;

  CandidateCriterionEvalDto({
    required this.criterionId,
    required this.criterionName,
    required this.matchStatus,
    this.isRequired = false,
    this.aiReason,
  });

  factory CandidateCriterionEvalDto.fromJson(Map<String, dynamic> json) {
    return CandidateCriterionEvalDto(
      criterionId: (json['criterionId'] as num?)?.toInt() ?? 0,
      criterionName: (json['criterionName'] ?? '').toString(),
      matchStatus:
          (json['matchStatus'] ?? json['status'] ?? 'UNKNOWN').toString().toUpperCase(),
      isRequired: json['isRequired'] as bool? ?? false,
      aiReason: json['aiReason'] as String?,
    );
  }
}

class RecruiterCandidateItemDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final String jobSeekerId;
  final String fullName;
  final String? email;
  final String? phoneNumber;
  final String? avatarUrl;
  final String? workDate;
  final String? startTime;
  final String? endTime;
  final String? recurringShiftName;
  final String status;
  final String appliedAtUtc;
  final num? averageRating;
  final int totalReviewsCount;
  final int completedShiftsCount;
  final int noShowCount;
  final String aiScreeningStatus;
  final int matchedCriteriaCount;
  final int totalCriteriaCount;
  final bool hasCvSnapshot;
  final bool hasReview;
  final List<String> skills;
  final List<CandidateCriterionEvalDto> criteriaResults;

  RecruiterCandidateItemDto({
    required this.applicationId,
    required this.jobId,
    this.jobTitle = '',
    required this.jobSeekerId,
    required this.fullName,
    this.email,
    this.phoneNumber,
    this.avatarUrl,
    this.workDate,
    this.startTime,
    this.endTime,
    this.recurringShiftName,
    required this.status,
    required this.appliedAtUtc,
    this.averageRating,
    this.totalReviewsCount = 0,
    this.completedShiftsCount = 0,
    this.noShowCount = 0,
    this.aiScreeningStatus = 'PENDING',
    this.matchedCriteriaCount = 0,
    this.totalCriteriaCount = 0,
    this.hasCvSnapshot = false,
    this.hasReview = false,
    this.skills = const [],
    this.criteriaResults = const [],
  });

  factory RecruiterCandidateItemDto.fromJson(Map<String, dynamic> json,
      {String fallbackJobTitle = ''}) {
    final rawSkills = (json['skills'] as List<dynamic>?) ?? [];
    final skillNames = rawSkills.map((s) {
      if (s is Map<String, dynamic>) {
        return (s['skillName'] ?? s['name'] ?? '').toString();
      }
      return s.toString();
    }).where((s) => s.isNotEmpty).toList();

    return RecruiterCandidateItemDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? fallbackJobTitle).toString(),
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      fullName: (json['fullName'] ?? 'Ứng viên').toString(),
      email: json['email'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      workDate: json['workDate'] as String?,
      startTime: json['startTime'] as String?,
      endTime: json['endTime'] as String?,
      recurringShiftName: json['recurringShiftName'] as String?,
      status: _normalizeAppStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      averageRating: json['averageRating'] as num?,
      totalReviewsCount: (json['totalReviewsCount'] as num?)?.toInt() ?? 0,
      completedShiftsCount:
          (json['completedShiftsCount'] as num?)?.toInt() ?? 0,
      noShowCount: (json['noShowCount'] as num?)?.toInt() ?? 0,
      aiScreeningStatus: (json['aiScreeningStatus'] ?? 'PENDING').toString(),
      matchedCriteriaCount:
          (json['matchedCriteriaCount'] as num?)?.toInt() ?? 0,
      totalCriteriaCount: (json['totalCriteriaCount'] as num?)?.toInt() ?? 0,
      hasCvSnapshot: json['hasCvSnapshot'] as bool? ?? false,
      hasReview: json['hasReview'] as bool? ?? false,
      skills: skillNames,
      criteriaResults: (json['criteriaResults'] as List<dynamic>?)
              ?.map((e) =>
                  CandidateCriterionEvalDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
    );
  }
}

class CandidatePortfolioItemDto {
  final int id;
  final String mediaType; // IMAGE | VIDEO | LINK
  final String mediaUrl;
  final String? caption;
  final int displayOrder;

  CandidatePortfolioItemDto({
    required this.id,
    required this.mediaType,
    required this.mediaUrl,
    this.caption,
    this.displayOrder = 0,
  });

  static String _normalizeMediaType(dynamic rawType, String url) {
    final t = rawType?.toString().trim().toUpperCase() ?? '';
    final lowerUrl = url.toLowerCase();
    if (t == 'VIDEO' ||
        t == '1' ||
        RegExp(r'\.(mp4|webm|mov|ogg)(\?|$)').hasMatch(lowerUrl)) {
      return 'VIDEO';
    }
    if (t == 'LINK' || t == '2') {
      return 'LINK';
    }
    if (t == 'IMAGE' ||
        t == '0' ||
        RegExp(r'\.(jpg|jpeg|png|webp|gif|svg)(\?|$)').hasMatch(lowerUrl)) {
      return 'IMAGE';
    }
    if (lowerUrl.startsWith('http://') || lowerUrl.startsWith('https://')) {
      return 'LINK';
    }
    return 'IMAGE';
  }

  factory CandidatePortfolioItemDto.fromJson(Map<String, dynamic> json) {
    final url = (json['mediaUrl'] ?? '').toString();
    return CandidatePortfolioItemDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      mediaType: _normalizeMediaType(json['mediaType'], url),
      mediaUrl: url,
      caption: json['caption'] as String?,
      displayOrder: (json['displayOrder'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterCandidateDetailDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final String status;
  final String? statusReason;
  final String? coverLetter;
  final String? cvSnapshotUrl;
  final String jobSeekerId;
  final String fullName;
  final String? email;
  final String? phoneNumber;
  final String? avatarUrl;
  final String? address;
  final String? selfIntroduction;
  final num? averageRating;
  final int totalReviewsCount;
  final int completedShiftsCount;
  final int noShowCount;
  final String? workDate;
  final String? startTime;
  final String? endTime;
  final String appliedAtUtc;
  final String aiScreeningStatus;
  final List<String> skills;
  final List<CandidatePortfolioItemDto> portfolioMedia;
  final List<CandidateCriterionEvalDto> criteriaEvaluations;
  final bool hasReview;

  RecruiterCandidateDetailDto({
    required this.applicationId,
    required this.jobId,
    required this.jobTitle,
    required this.status,
    this.statusReason,
    this.coverLetter,
    this.cvSnapshotUrl,
    required this.jobSeekerId,
    required this.fullName,
    this.email,
    this.phoneNumber,
    this.avatarUrl,
    this.address,
    this.selfIntroduction,
    this.averageRating,
    this.totalReviewsCount = 0,
    this.completedShiftsCount = 0,
    this.noShowCount = 0,
    this.workDate,
    this.startTime,
    this.endTime,
    required this.appliedAtUtc,
    this.aiScreeningStatus = 'PENDING',
    this.skills = const [],
    this.portfolioMedia = const [],
    this.criteriaEvaluations = const [],
    this.hasReview = false,
  });

  factory RecruiterCandidateDetailDto.fromJson(Map<String, dynamic> json) {
    final rawSkills = (json['skills'] as List<dynamic>?) ?? [];
    final skillNames = rawSkills.map((s) {
      if (s is Map<String, dynamic>) {
        return (s['skillName'] ?? s['name'] ?? '').toString();
      }
      return s.toString();
    }).where((s) => s.isNotEmpty).toList();

    return RecruiterCandidateDetailDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      status: _normalizeAppStatus(json['status']),
      statusReason: json['statusReason'] as String?,
      coverLetter: json['coverLetter'] as String?,
      cvSnapshotUrl: json['cvSnapshotUrl'] as String?,
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      fullName: (json['fullName'] ?? '').toString(),
      email: json['email'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      address: json['address'] as String?,
      selfIntroduction: json['selfIntroduction'] as String?,
      averageRating: json['averageRating'] as num?,
      totalReviewsCount: (json['totalReviewsCount'] as num?)?.toInt() ?? 0,
      completedShiftsCount:
          (json['completedShiftsCount'] as num?)?.toInt() ?? 0,
      noShowCount: (json['noShowCount'] as num?)?.toInt() ?? 0,
      workDate: json['workDate'] as String?,
      startTime: json['startTime'] as String?,
      endTime: json['endTime'] as String?,
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      aiScreeningStatus: (json['aiScreeningStatus'] ?? 'PENDING').toString(),
      skills: skillNames,
      portfolioMedia: (json['portfolioMedia'] as List<dynamic>?)
              ?.map((e) =>
                  CandidatePortfolioItemDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      criteriaEvaluations: (json['criteriaEvaluations'] as List<dynamic>?)
              ?.map((e) =>
                  CandidateCriterionEvalDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      hasReview: json['review'] != null || (json['hasReview'] as bool? ?? false),
    );
  }
}

class PackageDto {
  final int id;
  final String name;
  final String? description;
  final num price;
  final int? normalPostLimit;
  final int? urgentPostLimit;

  PackageDto({
    required this.id,
    required this.name,
    this.description,
    required this.price,
    this.normalPostLimit,
    this.urgentPostLimit,
  });

  factory PackageDto.fromJson(Map<String, dynamic> json) {
    return PackageDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      name: (json['name'] ?? '').toString(),
      description: json['description'] as String?,
      price: json['price'] as num? ?? 0,
      normalPostLimit: (json['normalPostLimit'] as num?)?.toInt(),
      urgentPostLimit: (json['urgentPostLimit'] as num?)?.toInt(),
    );
  }
}

class PurchasePackageResultDto {
  final int purchaseId;
  final int packageId;
  final String packageName;
  final int orderCode;
  final num pricePaid;
  final String status;
  final String checkoutUrl;
  final String qrCode;

  PurchasePackageResultDto({
    required this.purchaseId,
    required this.packageId,
    required this.packageName,
    required this.orderCode,
    required this.pricePaid,
    required this.status,
    required this.checkoutUrl,
    required this.qrCode,
  });

  factory PurchasePackageResultDto.fromJson(Map<String, dynamic> json) {
    return PurchasePackageResultDto(
      purchaseId: (json['purchaseId'] as num?)?.toInt() ?? 0,
      packageId: (json['packageId'] as num?)?.toInt() ?? 0,
      packageName: (json['packageName'] ?? '').toString(),
      orderCode: (json['orderCode'] as num?)?.toInt() ?? 0,
      pricePaid: json['pricePaid'] as num? ?? 0,
      status: (json['status'] ?? 'PENDING').toString().toUpperCase(),
      checkoutUrl: (json['checkoutUrl'] ?? '').toString(),
      qrCode: (json['qrCode'] ?? '').toString(),
    );
  }
}

class TransactionHistoryItemDto {
  final int purchaseId;
  final int orderCode;
  final String packageName;
  final num pricePaid;
  final String status;
  final int? normalPostLimit;
  final int? urgentPostLimit;
  final String purchasedAtUtc;

  TransactionHistoryItemDto({
    required this.purchaseId,
    required this.orderCode,
    required this.packageName,
    required this.pricePaid,
    required this.status,
    this.normalPostLimit,
    this.urgentPostLimit,
    required this.purchasedAtUtc,
  });

  factory TransactionHistoryItemDto.fromJson(Map<String, dynamic> json) {
    return TransactionHistoryItemDto(
      purchaseId: (json['purchaseId'] as num?)?.toInt() ?? 0,
      orderCode: (json['orderCode'] as num?)?.toInt() ?? 0,
      packageName: (json['packageName'] ?? '').toString(),
      pricePaid: json['pricePaid'] as num? ?? 0,
      status: (json['status'] ?? 'PENDING').toString().toUpperCase(),
      normalPostLimit: (json['normalPostLimit'] as num?)?.toInt(),
      urgentPostLimit: (json['urgentPostLimit'] as num?)?.toInt(),
      purchasedAtUtc: (json['purchasedAtUtc'] ?? '').toString(),
    );
  }
}
