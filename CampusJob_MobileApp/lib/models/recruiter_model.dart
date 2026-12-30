import '../core/utils/date_formatter.dart';
import 'job_model.dart';

const aiRequiredCriteriaNotMet = 'REQUIRED_CRITERIA_NOT_MET';
const aiNeedsVerification = 'NEEDS_VERIFICATION';

String? requiredCriteriaResultLabel(String? recommendation) =>
    switch (recommendation) {
      aiRequiredCriteriaNotMet => 'Không phù hợp',
      aiNeedsVerification => 'Cần xác minh',
      _ => null,
    };

String formatAiMatchPercentage(double percentage) {
  final number =
      percentage.toStringAsFixed(2).replaceFirst(RegExp(r'\.?0+$'), '');
  return '${number.replaceAll('.', ',')}%';
}

double? _parseAiMatchPercentage(
  Map<String, dynamic> json,
  int matched,
  int total,
) {
  if (json.containsKey('aiMatchPercentage')) {
    return (json['aiMatchPercentage'] as num?)?.toDouble();
  }
  final status = json['aiScreeningStatus']?.toString().toUpperCase();
  return (status == 'COMPLETED' || status == '2') && total > 0
      ? 100 * matched / total
      : null;
}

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

/// Chuẩn hóa loại tin tuyển dụng về int (1: Theo ca, 2: Ca định kỳ, 3: Dự án/Deadline).
int normalizeCandidateJobType(dynamic val) {
  if (val is num) {
    final v = val.toInt();
    if (v == 2 || v == 3) return v;
    return 1;
  }
  final s = (val ?? '').toString().trim().toUpperCase().replaceAll(RegExp(r'[_\s-]'), '');
  if (s == '2' || s == 'RECURRINGPARTTIME') return 2;
  if (s == '3' || s == 'PROJECTDEADLINE') return 3;
  return 1;
}

class RecruiterProfileDto {
  final String id;
  final String companyName;
  final String? companyAddress;
  final String? description;
  final String? logoUrl;
  final String? websiteUrl;
  final String? contactPhone;
  final String? contactEmail;
  final bool isVerified;
  final String? employerType;
  final String verificationStatus;
  final String? verifiedEmployerType;
  final String? verifiedBadgeLabel;
  final String? verifiedTaxCode;
  final String? citizenIdMasked;
  final String? verifiedFullName;
  final String? cccdExpiryDate;
  final String? verifiedAtUtc;
  final String? privacyConsentAtUtc;

  RecruiterProfileDto({
    required this.id,
    required this.companyName,
    this.companyAddress,
    this.description,
    this.logoUrl,
    this.websiteUrl,
    this.contactPhone,
    this.contactEmail,
    this.isVerified = false,
    this.employerType,
    this.verificationStatus = 'UNVERIFIED',
    this.verifiedEmployerType,
    this.verifiedBadgeLabel,
    this.verifiedTaxCode,
    this.citizenIdMasked,
    this.verifiedFullName,
    this.cccdExpiryDate,
    this.verifiedAtUtc,
    this.privacyConsentAtUtc,
  });

  bool get hasContactMethod =>
      (contactPhone?.trim().isNotEmpty ?? false) ||
      (contactEmail?.trim().isNotEmpty ?? false);

  List<String> get missingPublishingProfileFields {
    final missing = <String>[];
    if (companyName.trim().isEmpty) missing.add('Tên đơn vị / người đại diện');
    if (companyAddress?.trim().isEmpty ?? true) {
      missing.add('Địa chỉ làm việc');
    }
    if (!hasContactMethod) {
      missing.add('Phương thức liên lạc (SĐT hoặc Email)');
    }
    if (description?.trim().isEmpty ?? true) {
      missing.add('Giới thiệu & nhu cầu công việc');
    }
    return missing;
  }

  bool get hasCompletePublishingProfile =>
      missingPublishingProfileFields.isEmpty;

  factory RecruiterProfileDto.fromJson(Map<String, dynamic> json) {
    final isVer = json['isVerified'] as bool? ?? false;
    return RecruiterProfileDto(
      id: (json['id'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAddress: json['companyAddress'] as String?,
      description: json['description'] as String?,
      logoUrl: json['logoUrl'] as String?,
      websiteUrl: json['websiteUrl'] as String?,
      contactPhone: json['contactPhone'] as String?,
      contactEmail: json['contactEmail'] as String?,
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
  final String? backupContactPhone;
  final String? citizenIdMaskedSnapshot;
  final String? storeName;
  final String? ownerOrManagerName;
  final String? householdTaxCode;
  final String? storefrontPublicUrl;
  final String? legalCompanyName;
  final String? brandName;
  final String? enterpriseTaxCode;
  final String? registeredHeadquartersAddress;
  final String? branchAddress;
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
    this.backupContactPhone,
    this.citizenIdMaskedSnapshot,
    this.storeName,
    this.ownerOrManagerName,
    this.householdTaxCode,
    this.storefrontPublicUrl,
    this.legalCompanyName,
    this.brandName,
    this.enterpriseTaxCode,
    this.registeredHeadquartersAddress,
    this.branchAddress,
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
      backupContactPhone: json['backupContactPhone'] as String?,
      citizenIdMaskedSnapshot: json['citizenIdMaskedSnapshot'] as String?,
      storeName: json['storeName'] as String?,
      ownerOrManagerName: json['ownerOrManagerName'] as String?,
      householdTaxCode: json['householdTaxCode'] as String?,
      storefrontPublicUrl: json['storefrontPublicUrl'] as String?,
      legalCompanyName: json['legalCompanyName'] as String?,
      brandName: json['brandName'] as String?,
      enterpriseTaxCode: json['enterpriseTaxCode'] as String?,
      registeredHeadquartersAddress:
          json['registeredHeadquartersAddress'] as String?,
      branchAddress: json['branchAddress'] as String?,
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
  final String? citizenIdMasked;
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
    this.citizenIdMasked,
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
      citizenIdMasked: json['citizenIdMasked'] as String?,
      latestRequest: json['latestRequest'] is Map<String, dynamic>
          ? RecruiterVerificationRequestDto.fromJson(
              json['latestRequest'] as Map<String, dynamic>)
          : null,
      history: hist,
    );
  }
}

String verificationDocumentTypeLabel(String docType) {
  switch (docType.trim().toUpperCase()) {
    case 'BUSINESS_LICENSE':
      return 'Giấy ĐKDN / ĐKHKD';
    case 'STOREFRONT_PHOTO':
      return 'Ảnh biển hiệu / Cơ sở';
    case 'AUTHORIZATION_LETTER':
      return 'Giấy ủy quyền / Thẻ HR';
    case 'REPRESENTATIVE_ID_CARD':
      return 'Giấy tờ định danh / CCCD';
    default:
      return 'Tài liệu minh chứng khác';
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

class RecruiterDashboardTrendDto {
  final String dayLabel;
  final int count;

  const RecruiterDashboardTrendDto({
    required this.dayLabel,
    required this.count,
  });

  factory RecruiterDashboardTrendDto.fromJson(Map<String, dynamic> json) {
    return RecruiterDashboardTrendDto(
      dayLabel: (json['dayLabel'] ?? json['label'] ?? json['date'] ?? '').toString(),
      count: (json['count'] as num?)?.toInt() ?? 0,
    );
  }
}

class RecruiterDashboardDto {
  final int openJobsCount;
  final int totalJobsCount;
  final int pendingApplicationsCount;
  final int rangePendingApplicationsCount;
  final int offeredApplicationsCount;
  final int confirmedApplicationsCount;
  final int completedApplicationsCount;
  final int rejectedApplicationsCount;
  final int totalApplicationsCount;
  final RecruiterQuotaDto quota;
  final List<RecruiterPendingCandidatePreviewDto> recentPendingCandidates;
  final List<RecruiterRecentJobDto> recentJobs;
  final List<RecruiterDashboardTrendDto> weeklyTrends;

  RecruiterDashboardDto({
    required this.openJobsCount,
    required this.totalJobsCount,
    required this.pendingApplicationsCount,
    this.rangePendingApplicationsCount = 0,
    required this.offeredApplicationsCount,
    required this.confirmedApplicationsCount,
    required this.completedApplicationsCount,
    required this.rejectedApplicationsCount,
    required this.totalApplicationsCount,
    required this.quota,
    required this.recentPendingCandidates,
    required this.recentJobs,
    this.weeklyTrends = const [],
  });

  factory RecruiterDashboardDto.fromJson(Map<String, dynamic> json) {
    final pending = (json['pendingApplicationsCount'] as num?)?.toInt() ?? 0;
    return RecruiterDashboardDto(
      openJobsCount: (json['openJobsCount'] as num?)?.toInt() ?? 0,
      totalJobsCount: (json['totalJobsCount'] as num?)?.toInt() ?? 0,
      pendingApplicationsCount: pending,
      rangePendingApplicationsCount:
          (json['rangePendingApplicationsCount'] as num?)?.toInt() ?? pending,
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
      weeklyTrends: (json['weeklyTrends'] as List<dynamic>?)
              ?.map((e) => RecruiterDashboardTrendDto.fromJson(
                  e as Map<String, dynamic>))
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
  final double? latitude;
  final double? longitude;
  final String? locationSource;
  final num? salary;
  final String? salaryType;
  final String status;
  final bool isHidden;
  final String aiModerationStatus;
  final String managerModerationStatus;
  final String createdAtUtc;
  final String? expiredAtUtc;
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
    this.latitude,
    this.longitude,
    this.locationSource,
    this.salary,
    this.salaryType,
    required this.status,
    this.isHidden = false,
    this.aiModerationStatus = 'PENDING',
    this.managerModerationStatus = 'PENDING',
    required this.createdAtUtc,
    this.expiredAtUtc,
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
      latitude: (json['latitude'] as num?)?.toDouble(),
      longitude: (json['longitude'] as num?)?.toDouble(),
      locationSource: json['locationSource']?.toString(),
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
      expiredAtUtc: json['expiredAtUtc'] as String?,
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

  bool get isExpired {
    if (status == 'EXPIRED') return true;
    if (expiredAtUtc == null || expiredAtUtc!.isEmpty) return false;
    final dt = DateFormatter.tryParseUtc(expiredAtUtc);
    return dt != null && dt.isBefore(DateTime.now().toUtc());
  }

  /// Đồng bộ rule với Web/BE: cho sửa khi DRAFT,
  /// hoặc OPEN chưa hết hạn đang CHANGES_REQUESTED hoặc chưa có ứng viên (chặn khi bị từ chối kiểm duyệt).
  bool get canEditJob {
    if (managerModerationStatus == 'REJECTED' ||
        aiModerationStatus == 'REJECTED') {
      return false;
    }
    if (status == 'DRAFT') return true;
    if (status != 'OPEN' || isExpired) return false;
    if (managerModerationStatus == 'CHANGES_REQUESTED') return true;
    return totalApplications == 0;
  }
}

String jobTypeBadgeLabel(int jobType) {
  switch (jobType) {
    case 2:
      return 'Part-time định kỳ';
    case 3:
      return 'Dự án / Freelance';
    default:
      return 'Theo ca cụ thể';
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
  final double? latitude;
  final double? longitude;
  final String? locationSource;
  final num? salary;
  final String? salaryType;
  final String status;
  final bool isHidden;
  final String aiModerationStatus;
  final String managerModerationStatus;
  final String? moderationReason;
  final String? moderationReasonSource;
  final String? aiModerationReason;
  final String? managerModerationNote;
  final bool isResubmittedAfterChangesRequested;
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

  int get totalVacancies {
    if (jobType == 1 && shifts.isNotEmpty) {
      return shifts.fold<int>(0, (sum, s) => sum + s.vacancies);
    }
    if (jobType == 2 && recurringShifts.isNotEmpty) {
      return recurringShifts.fold<int>(0, (sum, r) => sum + r.vacancies);
    }
    return vacancies;
  }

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
    this.latitude,
    this.longitude,
    this.locationSource,
    this.salary,
    this.salaryType,
    required this.status,
    this.isHidden = false,
    this.aiModerationStatus = 'PENDING',
    this.managerModerationStatus = 'NOT_REQUIRED',
    this.moderationReason,
    this.moderationReasonSource,
    this.aiModerationReason,
    this.managerModerationNote,
    this.isResubmittedAfterChangesRequested = false,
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
      latitude: (json['latitude'] as num?)?.toDouble(),
      longitude: (json['longitude'] as num?)?.toDouble(),
      locationSource: json['locationSource']?.toString(),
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
      moderationReasonSource: json['moderationReasonSource'] as String?,
      aiModerationReason: json['aiModerationReason'] as String?,
      managerModerationNote: json['managerModerationNote'] as String?,
      isResubmittedAfterChangesRequested:
          json['isResubmittedAfterChangesRequested'] as bool? ?? false,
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
  final String? criterionValue;
  final String matchStatus;
  final bool isRequired;
  final String? aiReason;

  /// AI, SYSTEM (hệ thống xét) hoặc RECRUITER (nhà tuyển dụng tự xem, không tính điểm).
  final String evaluatedBy;
  final bool isEvaluated;

  bool get isForRecruiter => evaluatedBy == 'RECRUITER';
  bool get isBySystem => evaluatedBy == 'SYSTEM';

  CandidateCriterionEvalDto({
    required this.criterionId,
    required this.criterionName,
    this.criterionValue,
    required this.matchStatus,
    this.isRequired = false,
    this.aiReason,
    this.evaluatedBy = 'AI',
    this.isEvaluated = true,
  });

  static String _normalizeMatchStatus(dynamic raw) {
    if (raw is num) {
      switch (raw.toInt()) {
        case 0:
          return 'MATCH';
        case 1:
          return 'NO_MATCH';
        default:
          return 'UNKNOWN';
      }
    }
    final upper = (raw ?? 'UNKNOWN').toString().trim().toUpperCase();
    if (upper == '0' || upper == 'MATCH') return 'MATCH';
    if (upper == '1' || upper == 'NO_MATCH' || upper == 'NOMATCH') {
      return 'NO_MATCH';
    }
    return 'UNKNOWN';
  }

  factory CandidateCriterionEvalDto.fromJson(Map<String, dynamic> json) {
    return CandidateCriterionEvalDto(
      criterionId: (json['criterionId'] as num?)?.toInt() ?? 0,
      criterionName: (json['criterionName'] ?? '').toString(),
      criterionValue: json['criterionValue'] as String?,
      matchStatus: _normalizeMatchStatus(json['matchStatus'] ?? json['status']),
      isRequired: json['isRequired'] as bool? ?? false,
      aiReason: json['aiReason'] as String?,
      evaluatedBy: (json['evaluatedBy'] ?? 'AI').toString().toUpperCase(),
      // Danh sách ứng viên dùng chuỗi "UNPROCESSED", chi tiết để null khi chưa chấm.
      isEvaluated: (json['matchStatus'] ?? json['status']) != null &&
          (json['matchStatus'] ?? json['status']).toString().toUpperCase() !=
              'UNPROCESSED',
    );
  }
}

class RecruiterCandidateItemDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final int jobType; // 1: SpecificShift, 2: RecurringParttime, 3: ProjectDeadline
  final String jobSeekerId;
  final String fullName;
  final String? email;
  final String? phoneNumber;
  final String? avatarUrl;
  final String? workDate;
  final String? startTime;
  final String? endTime;
  final String? workStartsAtUtc;
  final String? workEndsAtUtc;
  final String? firstShiftEndsAtUtc;
  final String? offerExpiresAtUtc;
  final String? deadline;
  final String? recurringShiftName;
  final String? recurringDaysOfWeek;
  final String status;
  final String appliedAtUtc;
  final num? averageRating;
  final int totalReviewsCount;
  final int completedShiftsCount;
  final int noShowCount;
  final String aiScreeningStatus;
  final double? aiMatchPercentage;
  final String? aiScreeningRecommendation;
  final int matchedCriteriaCount;
  final int totalCriteriaCount;
  final bool hasCvSnapshot;
  final bool hasReview;
  final bool isRemote;
  final bool? isReviewEligibleRaw;
  final List<String> skills;
  final List<CandidateCriterionEvalDto> criteriaResults;

  bool get isSpecificShift => jobType == 1;
  bool get isRecurringParttime => jobType == 2;
  bool get isProjectDeadline => jobType == 3;
  bool get isReviewEligible =>
      isReviewEligibleRaw ?? (isRemote || isProjectDeadline);

  RecruiterCandidateItemDto({
    required this.applicationId,
    required this.jobId,
    this.jobTitle = '',
    this.jobType = 1,
    required this.jobSeekerId,
    required this.fullName,
    this.email,
    this.phoneNumber,
    this.avatarUrl,
    this.workDate,
    this.startTime,
    this.endTime,
    this.workStartsAtUtc,
    this.workEndsAtUtc,
    this.firstShiftEndsAtUtc,
    this.offerExpiresAtUtc,
    this.deadline,
    this.recurringShiftName,
    this.recurringDaysOfWeek,
    required this.status,
    required this.appliedAtUtc,
    this.averageRating,
    this.totalReviewsCount = 0,
    this.completedShiftsCount = 0,
    this.noShowCount = 0,
    this.aiScreeningStatus = 'PENDING',
    this.aiMatchPercentage,
    this.aiScreeningRecommendation,
    this.matchedCriteriaCount = 0,
    this.totalCriteriaCount = 0,
    this.hasCvSnapshot = false,
    this.hasReview = false,
    this.isRemote = false,
    this.isReviewEligibleRaw,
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
    final matchedCriteriaCount =
        (json['matchedCriteriaCount'] as num?)?.toInt() ?? 0;
    final totalCriteriaCount = (json['totalCriteriaCount'] as num?)?.toInt() ?? 0;

    return RecruiterCandidateItemDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? fallbackJobTitle).toString(),
      jobType: normalizeCandidateJobType(json['jobType']),
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      fullName: (json['fullName'] ?? 'Ứng viên').toString(),
      email: json['email'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      workDate: json['workDate'] as String?,
      startTime: json['startTime'] as String?,
      endTime: json['endTime'] as String?,
      workStartsAtUtc: json['workStartsAtUtc'] as String?,
      workEndsAtUtc: json['workEndsAtUtc'] as String?,
      firstShiftEndsAtUtc: json['firstShiftEndsAtUtc'] as String?,
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
      deadline: json['deadline'] as String?,
      recurringShiftName: json['recurringShiftName'] as String?,
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      status: _normalizeAppStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      averageRating: json['averageRating'] as num?,
      totalReviewsCount: (json['totalReviewsCount'] as num?)?.toInt() ?? 0,
      completedShiftsCount:
          (json['completedShiftsCount'] as num?)?.toInt() ?? 0,
      noShowCount: (json['noShowCount'] as num?)?.toInt() ?? 0,
      aiScreeningStatus: (json['aiScreeningStatus'] ?? 'PENDING').toString(),
      aiMatchPercentage:
          _parseAiMatchPercentage(json, matchedCriteriaCount, totalCriteriaCount),
      aiScreeningRecommendation: json['aiScreeningRecommendation'] as String?,
      matchedCriteriaCount: matchedCriteriaCount,
      totalCriteriaCount: totalCriteriaCount,
      hasCvSnapshot: json['hasCvSnapshot'] as bool? ?? false,
      hasReview: json['hasReview'] as bool? ?? false,
      isRemote: json['isRemote'] as bool? ?? false,
      isReviewEligibleRaw: json['isReviewEligible'] as bool?,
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

String? formatProficiencyLevelVi(dynamic raw) {
  if (raw == null) return null;
  final text = raw.toString().trim().toUpperCase();
  if (text.isEmpty) return null;
  if (text == '0' || text == 'BEGINNER') return 'Cơ bản';
  if (text == '1' || text == 'INTERMEDIATE') return 'Trung cấp';
  if (text == '2' || text == 'ADVANCED') return 'Nâng cao';
  return null;
}

String? formatEmploymentTypeVi(dynamic raw) {
  if (raw == null) return null;
  final normalized =
      raw.toString().replaceAll(RegExp(r'[_\s-]'), '').toUpperCase();
  if (normalized.isEmpty) return null;
  if (normalized == '0' || normalized == 'FULLTIME') return 'Toàn thời gian';
  if (normalized == '1' || normalized == 'PARTTIME') return 'Bán thời gian';
  if (normalized == '2' || normalized == 'INTERNSHIP') return 'Thực tập';
  if (normalized == '3' || normalized == 'VOLUNTEER') return 'Tình nguyện';
  if (normalized == '4' || normalized == 'OTHER') return 'Khác';
  return null;
}

String formatDaysOfWeekVi(String? raw) {
  if (raw == null || raw.trim().isEmpty) return '';
  const names = {
    1: 'T2',
    2: 'T3',
    3: 'T4',
    4: 'T5',
    5: 'T6',
    6: 'T7',
    7: 'CN',
  };
  final nums = RegExp(r'\d+')
      .allMatches(raw)
      .map((m) => int.tryParse(m.group(0)!) ?? -1)
      .map((d) => d == 0 ? 7 : d)
      .where((d) => d >= 1 && d <= 7)
      .toSet()
      .toList()
    ..sort();
  if (nums.isEmpty) return '';
  return nums.map((n) => names[n] ?? 'T$n').join(', ');
}

class CandidateSkillItemDto {
  final int skillId;
  final String skillName;
  final String? proficiencyLevel;

  const CandidateSkillItemDto({
    this.skillId = 0,
    required this.skillName,
    this.proficiencyLevel,
  });

  String? get proficiencyLabelVi => formatProficiencyLevelVi(proficiencyLevel);

  factory CandidateSkillItemDto.fromJson(dynamic raw) {
    if (raw is Map<String, dynamic>) {
      return CandidateSkillItemDto(
        skillId: (raw['skillId'] as num?)?.toInt() ?? 0,
        skillName: (raw['skillName'] ?? raw['name'] ?? '').toString(),
        proficiencyLevel: raw['proficiencyLevel']?.toString(),
      );
    }
    return CandidateSkillItemDto(skillName: raw.toString());
  }
}

class WorkExperienceEvidenceDto {
  final int id;
  final String originalFileName;
  final String contentType;
  final String uploadedAtUtc;

  const WorkExperienceEvidenceDto({
    required this.id,
    required this.originalFileName,
    this.contentType = '',
    this.uploadedAtUtc = '',
  });

  bool get isImage =>
      contentType.toLowerCase().startsWith('image/') ||
      RegExp(r'\.(jpg|jpeg|png|webp|gif)$', caseSensitive: false)
          .hasMatch(originalFileName);

  factory WorkExperienceEvidenceDto.fromJson(Map<String, dynamic> json) {
    return WorkExperienceEvidenceDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      originalFileName:
          (json['originalFileName'] ?? 'Ảnh minh chứng').toString(),
      contentType: (json['contentType'] ?? '').toString(),
      uploadedAtUtc: (json['uploadedAtUtc'] ?? '').toString(),
    );
  }
}

class CandidateWorkExperienceDto {
  final int id;
  final String companyName;
  final String position;
  final String? employmentType;
  final String? startDate;
  final String? endDate;
  final bool isCurrent;
  final String? recurringShift;
  final String? description;
  final List<WorkExperienceEvidenceDto> evidence;

  const CandidateWorkExperienceDto({
    this.id = 0,
    required this.companyName,
    required this.position,
    this.employmentType,
    this.startDate,
    this.endDate,
    this.isCurrent = false,
    this.recurringShift,
    this.description,
    this.evidence = const [],
  });

  String? get employmentTypeLabelVi => formatEmploymentTypeVi(employmentType);

  factory CandidateWorkExperienceDto.fromJson(Map<String, dynamic> json) {
    return CandidateWorkExperienceDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      companyName:
          (json['companyName'] ?? json['organization'] ?? '').toString(),
      position: (json['position'] ?? json['role'] ?? '').toString(),
      employmentType: json['employmentType']?.toString(),
      startDate: json['startDate'] as String?,
      endDate: json['endDate'] as String?,
      isCurrent: json['isCurrent'] as bool? ?? false,
      recurringShift: json['recurringShift'] as String?,
      description: json['description'] as String?,
      evidence: (json['evidence'] as List<dynamic>?)
              ?.map((e) => WorkExperienceEvidenceDto.fromJson(
                  e as Map<String, dynamic>))
              .toList() ??
          const [],
    );
  }
}

class CandidateStatusHistoryDto {
  final String fromStatus;
  final String toStatus;
  final String? reasonCode;
  final String? reason;
  final String changedAtUtc;

  const CandidateStatusHistoryDto({
    required this.fromStatus,
    required this.toStatus,
    this.reasonCode,
    this.reason,
    required this.changedAtUtc,
  });

  factory CandidateStatusHistoryDto.fromJson(Map<String, dynamic> json) {
    final code = (json['reasonCode'] as String?)?.trim();
    final rawReason = (json['details'] as String?)?.trim().isNotEmpty == true
        ? (json['details'] as String).trim()
        : (json['reason'] as String?)?.trim().isNotEmpty == true
            ? (json['reason'] as String).trim()
            : code;
    return CandidateStatusHistoryDto(
      fromStatus: _normalizeAppStatus(json['oldStatus'] ?? json['fromStatus']),
      toStatus: _normalizeAppStatus(
          json['newStatus'] ?? json['toStatus'] ?? json['status']),
      reasonCode: (code != null && code.isNotEmpty) ? code : null,
      reason: rawReason,
      changedAtUtc:
          (json['createdAtUtc'] ?? json['changedAtUtc'] ?? '').toString(),
    );
  }
}

class CandidateHistoricalReviewDto {
  final int id;
  final String recruiterName;
  final String? companyLogoUrl;
  final bool isCompanyVerified;
  final bool isCurrentRecruiter;
  final String jobTitle;
  final int rating;
  final String? comment;
  final String createdAtUtc;

  const CandidateHistoricalReviewDto({
    this.id = 0,
    required this.recruiterName,
    this.companyLogoUrl,
    this.isCompanyVerified = false,
    this.isCurrentRecruiter = false,
    required this.jobTitle,
    required this.rating,
    this.comment,
    required this.createdAtUtc,
  });

  factory CandidateHistoricalReviewDto.fromJson(Map<String, dynamic> json) {
    return CandidateHistoricalReviewDto(
      id: ((json['reviewId'] ?? json['id']) as num?)?.toInt() ?? 0,
      recruiterName: (json['companyName'] ??
              json['recruiterName'] ??
              'Nhà tuyển dụng')
          .toString(),
      companyLogoUrl: json['companyLogoUrl'] as String?,
      isCompanyVerified: json['isCompanyVerified'] as bool? ?? false,
      isCurrentRecruiter: json['isCurrentRecruiter'] as bool? ?? false,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      rating: (json['rating'] as num?)?.toInt() ?? 0,
      comment: json['comment'] as String?,
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
    );
  }
}

class CandidateHistoricalReviewsPageDto {
  final double? averageRating;
  final int totalReviewsCount;
  final int pageNumber;
  final int pageSize;
  final bool hasMore;
  final List<CandidateHistoricalReviewDto> reviews;

  const CandidateHistoricalReviewsPageDto({
    this.averageRating,
    this.totalReviewsCount = 0,
    this.pageNumber = 1,
    this.pageSize = 20,
    this.hasMore = false,
    this.reviews = const [],
  });

  factory CandidateHistoricalReviewsPageDto.fromJson(Map<String, dynamic> json) {
    final raw = (json['reviews'] ?? json['items']) as List<dynamic>? ?? const [];
    return CandidateHistoricalReviewsPageDto(
      averageRating: (json['averageRating'] as num?)?.toDouble(),
      totalReviewsCount: (json['totalReviewsCount'] as num?)?.toInt() ?? raw.length,
      pageNumber: (json['pageNumber'] as num?)?.toInt() ?? 1,
      pageSize: (json['pageSize'] as num?)?.toInt() ?? 20,
      hasMore: json['hasMore'] as bool? ?? false,
      reviews: raw
          .map((e) => CandidateHistoricalReviewDto.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class CandidateSubmittedReviewDto {
  final int id;
  final int rating;
  final String? comment;
  final String? createdAtUtc;
  final bool isHidden;

  const CandidateSubmittedReviewDto({
    this.id = 0,
    required this.rating,
    this.comment,
    this.createdAtUtc,
    this.isHidden = false,
  });

  factory CandidateSubmittedReviewDto.fromJson(Map<String, dynamic> json) {
    return CandidateSubmittedReviewDto(
      id: ((json['reviewId'] ?? json['id']) as num?)?.toInt() ?? 0,
      rating: (json['rating'] as num?)?.toInt() ?? 0,
      comment: json['comment'] as String?,
      createdAtUtc: json['createdAtUtc'] as String?,
      isHidden: json['isHidden'] as bool? ?? false,
    );
  }
}

class RecruiterCandidateDetailDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final String? jobStatus;
  final bool canSendOffer;
  final int jobType; // 1: SpecificShift, 2: RecurringParttime, 3: ProjectDeadline
  final String status;
  final String? statusReason;
  final String? coverLetter;
  final String? cvSnapshotUrl;
  final String jobSeekerId;
  final String fullName;
  final String? email;
  final String? phoneNumber;
  final String? avatarUrl;
  final String? gender;
  final String? dateOfBirth;
  final String? address;
  final String? selfIntroduction;
  final num? averageRating;
  final int totalReviewsCount;
  final int completedShiftsCount;
  final int noShowCount;
  final String? workDate;
  final String? startTime;
  final String? endTime;
  final String? workStartsAtUtc;
  final String? workEndsAtUtc;
  final String? firstShiftEndsAtUtc;
  final String? offerExpiresAtUtc;
  final String? deadline;
  final String? recurringShiftName;
  final String? recurringDaysOfWeek;
  final String? recurringStartDate;
  final String? recurringEndDate;
  final bool isRemote;
  final int shiftVacancies;
  final int shiftConfirmedCount;
  final int shiftActiveOfferedCount;
  final String appliedAtUtc;
  final String aiScreeningStatus;
  final double? aiMatchPercentage;
  final String? aiScreeningRecommendation;
  final String? aiManualReviewReason;
  final bool hasAiConsent;
  final List<String> skills;
  final List<CandidateSkillItemDto> skillItems;
  final List<CandidatePortfolioItemDto> portfolioMedia;
  final List<CandidateCriterionEvalDto> criteriaEvaluations;
  final List<CandidateWorkExperienceDto> workExperiences;
  final List<CandidateStatusHistoryDto> statusHistory;
  final bool hasReview;
  final CandidateSubmittedReviewDto? review;
  final bool? isReviewEligibleRaw;
  final String? reviewDeadlineUtc;
  final bool? canSubmitReviewRaw;

  bool get isSpecificShift => jobType == 1;
  bool get isRecurringParttime => jobType == 2;
  bool get isProjectDeadline => jobType == 3;
  bool get isReviewEligible => isReviewEligibleRaw ?? (isRemote || isProjectDeadline);
  bool get canSubmitReview =>
      canSubmitReviewRaw ?? (isReviewEligible && status == 'COMPLETED' && !hasReview);

  RecruiterCandidateDetailDto({
    required this.applicationId,
    required this.jobId,
    required this.jobTitle,
    this.jobStatus,
    this.canSendOffer = true,
    this.jobType = 1,
    required this.status,
    this.statusReason,
    this.coverLetter,
    this.cvSnapshotUrl,
    required this.jobSeekerId,
    required this.fullName,
    this.email,
    this.phoneNumber,
    this.avatarUrl,
    this.gender,
    this.dateOfBirth,
    this.address,
    this.selfIntroduction,
    this.averageRating,
    this.totalReviewsCount = 0,
    this.completedShiftsCount = 0,
    this.noShowCount = 0,
    this.workDate,
    this.startTime,
    this.endTime,
    this.workStartsAtUtc,
    this.workEndsAtUtc,
    this.firstShiftEndsAtUtc,
    this.offerExpiresAtUtc,
    this.deadline,
    this.recurringShiftName,
    this.recurringDaysOfWeek,
    this.recurringStartDate,
    this.recurringEndDate,
    this.isRemote = false,
    this.shiftVacancies = 0,
    this.shiftConfirmedCount = 0,
    this.shiftActiveOfferedCount = 0,
    required this.appliedAtUtc,
    this.aiScreeningStatus = 'PENDING',
    this.aiMatchPercentage,
    this.aiScreeningRecommendation,
    this.aiManualReviewReason,
    this.hasAiConsent = true,
    this.skills = const [],
    this.skillItems = const [],
    this.portfolioMedia = const [],
    this.criteriaEvaluations = const [],
    this.workExperiences = const [],
    this.statusHistory = const [],
    this.hasReview = false,
    this.review,
    this.isReviewEligibleRaw,
    this.reviewDeadlineUtc,
    this.canSubmitReviewRaw,
  });

  factory RecruiterCandidateDetailDto.fromJson(Map<String, dynamic> json) {
    final rawSkills = (json['skills'] as List<dynamic>?) ?? [];
    final parsedSkillItems = rawSkills
        .map((s) => CandidateSkillItemDto.fromJson(s))
        .where((s) => s.skillName.isNotEmpty)
        .toList();
    final skillNames = parsedSkillItems.map((s) => s.skillName).toList();
    final rawReview = json['review'];
    final parsedReview = rawReview is Map<String, dynamic>
        ? CandidateSubmittedReviewDto.fromJson(rawReview)
        : null;
    final criteriaEvaluations = (json['criteriaEvaluations'] as List<dynamic>?)
            ?.map((e) =>
                CandidateCriterionEvalDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        const <CandidateCriterionEvalDto>[];

    return RecruiterCandidateDetailDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobStatus: json['jobStatus'] != null
          ? _normalizeJobStatus(json['jobStatus'])
          : null,
      canSendOffer: json['canSendOffer'] as bool? ?? true,
      jobType: normalizeCandidateJobType(json['jobType']),
      status: _normalizeAppStatus(json['status']),
      statusReason: json['statusReason'] as String?,
      coverLetter: json['coverLetter'] as String?,
      cvSnapshotUrl: json['cvSnapshotUrl'] as String?,
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      fullName: (json['fullName'] ?? '').toString(),
      email: json['email'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      gender: json['gender']?.toString(),
      dateOfBirth: json['dateOfBirth'] as String?,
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
      workStartsAtUtc: json['workStartsAtUtc'] as String?,
      workEndsAtUtc: json['workEndsAtUtc'] as String?,
      firstShiftEndsAtUtc: json['firstShiftEndsAtUtc'] as String?,
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
      deadline: json['deadline'] as String?,
      recurringShiftName: json['recurringShiftName'] as String?,
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      recurringStartDate: json['recurringStartDate'] as String?,
      recurringEndDate: json['recurringEndDate'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
      shiftVacancies: (json['shiftVacancies'] as num?)?.toInt() ?? 0,
      shiftConfirmedCount: (json['shiftConfirmedCount'] as num?)?.toInt() ?? 0,
      shiftActiveOfferedCount:
          (json['shiftActiveOfferedCount'] as num?)?.toInt() ?? 0,
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      aiScreeningStatus: (json['aiScreeningStatus'] ?? 'PENDING').toString(),
      aiMatchPercentage: _parseAiMatchPercentage(
        json,
        criteriaEvaluations.where((e) => e.matchStatus == 'MATCH').length,
        criteriaEvaluations.length,
      ),
      aiScreeningRecommendation: json['aiScreeningRecommendation'] as String?,
      aiManualReviewReason: json['aiManualReviewReason'] as String?,
      hasAiConsent: json['hasAiConsent'] as bool? ?? true,
      skills: skillNames,
      skillItems: parsedSkillItems,
      portfolioMedia: (json['portfolioMedia'] as List<dynamic>?)
              ?.map((e) =>
                  CandidatePortfolioItemDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      criteriaEvaluations: criteriaEvaluations,
      workExperiences: (json['workExperiences'] as List<dynamic>?)
              ?.map((e) =>
                  CandidateWorkExperienceDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      statusHistory: (json['statusHistory'] as List<dynamic>?)
              ?.map((e) =>
                  CandidateStatusHistoryDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      hasReview: parsedReview != null || (json['hasReview'] as bool? ?? false),
      review: parsedReview,
      isReviewEligibleRaw: json['isReviewEligible'] as bool?,
      reviewDeadlineUtc: json['reviewDeadlineUtc'] as String?,
      canSubmitReviewRaw: json['canSubmitReview'] as bool?,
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
/// Nhóm các đơn ứng tuyển của cùng một ứng viên trên cùng một tin tuyển dụng (theo ca / định kỳ).
class CandidateApplicationGroup {
  final String groupKey;
  final RecruiterCandidateItemDto primary;
  final List<RecruiterCandidateItemDto> applications;
  final String maxAppliedAtUtc;

  bool get isMultiShift => applications.length > 1;

  double? get aiMatchPercentage => bestAiApplication?.aiMatchPercentage;

  RecruiterCandidateItemDto? get bestAiApplication {
    RecruiterCandidateItemDto? best;
    var highest = double.negativeInfinity;
    for (final application in applications) {
      final score = application.aiMatchPercentage;
      if (score == null) continue;
      if (score > highest ||
          (score == highest &&
              best?.aiScreeningRecommendation == aiRequiredCriteriaNotMet &&
              application.aiScreeningRecommendation != aiRequiredCriteriaNotMet)) {
        highest = score;
        best = application;
      }
    }
    return best;
  }

  const CandidateApplicationGroup({
    required this.groupKey,
    required this.primary,
    required this.applications,
    required this.maxAppliedAtUtc,
  });
}

int candidateStatusPriority(String status) {
  switch (status.trim().toUpperCase()) {
    case 'PENDING':
      return 0;
    case 'OFFERED':
      return 1;
    case 'CONFIRMED':
      return 2;
    case 'COMPLETED':
      return 3;
    default:
      return 4;
  }
}

String shortCandidateStatusLabel(String status) {
  switch (status.trim().toUpperCase()) {
    case 'PENDING':
      return 'Chờ duyệt';
    case 'OFFERED':
      return 'Đã mời';
    case 'CONFIRMED':
      return 'Đã chốt';
    case 'COMPLETED':
      return 'Hoàn thành';
    case 'NO_SHOW':
      return 'Vắng mặt';
    case 'REJECTED':
      return 'Đã từ chối';
    case 'DECLINED':
      return 'Từ chối lời mời';
    case 'OFFER_EXPIRED':
      return 'Hết hạn lời mời';
    case 'WITHDRAWN':
      return 'Đã rút đơn';
    case 'CANCELLED_CONFLICT':
      return 'Hủy do trùng ca';
    default:
      return status;
  }
}

/// Định dạng tiêu đề ca lặp tránh lặp khung giờ khi tên ca vốn đã có `HH:mm`.
String formatRecurringShiftTitle(
  String? shiftName,
  String? startTime,
  String? endTime, {
  String separator = ' ',
}) {
  String hhmm(String? raw) {
    if (raw == null || raw.isEmpty) return '--:--';
    final parts = raw.split(':');
    if (parts.length >= 2) {
      return '${parts[0].padLeft(2, '0')}:${parts[1].padLeft(2, '0')}';
    }
    return raw;
  }

  final name = (shiftName != null && shiftName.trim().isNotEmpty)
      ? shiftName.trim()
      : 'Part-time định kỳ';
  if (RegExp(r'\d{1,2}:\d{2}').hasMatch(name)) {
    return name;
  }
  final timeRange = '${hhmm(startTime)}–${hhmm(endTime)}';
  return separator == ' ' ? '$name ($timeRange)' : '$name$separator$timeRange';
}

String formatShortShiftLabel({
  required int jobType,
  String? workDate,
  String? startTime,
  String? endTime,
  String? recurringShiftName,
  String? deadline,
}) {
  String hhmm(String? raw) {
    if (raw == null || raw.isEmpty) return '--:--';
    final parts = raw.split(':');
    if (parts.length >= 2) {
      return '${parts[0].padLeft(2, '0')}:${parts[1].padLeft(2, '0')}';
    }
    return raw;
  }

  String ddMM(String? raw) {
    if (raw == null || raw.isEmpty) return '';
    final dt = DateTime.tryParse(raw);
    if (dt != null) {
      final d = dt.toLocal();
      return '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}';
    }
    return raw;
  }

  if (jobType == 3) {
    final d = ddMM(deadline);
    return d.isNotEmpty ? 'Hạn $d' : 'Dự án / Freelance';
  }
  if (jobType == 2) {
    return formatRecurringShiftTitle(
      recurringShiftName,
      startTime,
      endTime,
      separator: ' · ',
    );
  }
  final timeRange = '${hhmm(startTime)}–${hhmm(endTime)}';
  final datePart = ddMM(workDate);
  return datePart.isNotEmpty ? '$datePart · $timeRange' : timeRange;
}

/// Gom nhóm đơn ứng tuyển theo `(jobId, jobSeekerId)` với tin theo ca / định kỳ.
/// Tin `ProjectDeadline` (`jobType == 3`) không gom nhóm.
List<CandidateApplicationGroup> groupCandidateApplications(
  List<RecruiterCandidateItemDto> items,
) {
  final buckets = <String, List<RecruiterCandidateItemDto>>{};
  for (final item in items) {
    final key = item.isProjectDeadline
        ? 'app_${item.applicationId}'
        : '${item.jobId}_${item.jobSeekerId}';
    buckets.putIfAbsent(key, () => <RecruiterCandidateItemDto>[]).add(item);
  }

  final groups = buckets.entries.map((entry) {
    final apps = List<RecruiterCandidateItemDto>.from(entry.value)
      ..sort((a, b) {
        final wd = (a.workDate ?? '').compareTo(b.workDate ?? '');
        if (wd != 0) return wd;
        final st = (a.startTime ?? '').compareTo(b.startTime ?? '');
        if (st != 0) return st;
        return a.applicationId.compareTo(b.applicationId);
      });

    var primary = apps.first;
    for (final app in apps.skip(1)) {
      if (candidateStatusPriority(app.status) <
          candidateStatusPriority(primary.status)) {
        primary = app;
      }
    }

    var maxApplied = apps.first.appliedAtUtc;
    for (final app in apps.skip(1)) {
      if (app.appliedAtUtc.compareTo(maxApplied) > 0) {
        maxApplied = app.appliedAtUtc;
      }
    }

    return CandidateApplicationGroup(
      groupKey: entry.key,
      primary: primary,
      applications: apps,
      maxAppliedAtUtc: maxApplied,
    );
  }).toList();

  groups.sort((a, b) {
    final timeCmp = b.maxAppliedAtUtc.compareTo(a.maxAppliedAtUtc);
    if (timeCmp != 0) return timeCmp;
    final prioCmp = candidateStatusPriority(a.primary.status)
        .compareTo(candidateStatusPriority(b.primary.status));
    if (prioCmp != 0) return prioCmp;
    return a.primary.applicationId.compareTo(b.primary.applicationId);
  });

  return groups;
}
class WorkActionGuardResult {
  final bool canReportNoShow;
  final String? noShowDisabledReason;
  final bool canConfirmComplete;
  final String? completeDisabledReason;

  const WorkActionGuardResult({
    required this.canReportNoShow,
    this.noShowDisabledReason,
    required this.canConfirmComplete,
    this.completeDisabledReason,
  });
}

/// Kiểm tra điều kiện thao tác Báo vắng / Hoàn thành theo loại tin và cửa sổ thời gian (72h sau kết thúc ca).
WorkActionGuardResult evaluateWorkActionGuard({
  required int jobType,
  String? workStartsAtUtc,
  String? workEndsAtUtc,
  String? firstShiftEndsAtUtc,
  String? deadline,
  DateTime? nowUtc,
}) {
  final now = (nowUtc ?? DateTime.now().toUtc()).toUtc();
  if (jobType == 3) {
    final parsedDeadline = deadline != null && deadline.isNotEmpty
        ? DateTime.tryParse(deadline)?.toUtc()
        : null;
    if (parsedDeadline != null &&
        now.isAfter(parsedDeadline.add(const Duration(hours: 72)))) {
      return const WorkActionGuardResult(
        canReportNoShow: false,
        noShowDisabledReason: 'Đã quá 72 giờ kể từ hạn bàn giao dự án.',
        canConfirmComplete: false,
        completeDisabledReason: 'Đã quá 72 giờ kể từ hạn bàn giao dự án.',
      );
    }
    if (parsedDeadline == null) {
      return const WorkActionGuardResult(
        canReportNoShow: false,
        noShowDisabledReason: 'Chưa xác định được hạn chót bàn giao dự án.',
        canConfirmComplete: true,
      );
    }
    if (now.isBefore(parsedDeadline)) {
      return const WorkActionGuardResult(
        canReportNoShow: false,
        noShowDisabledReason:
            'Chỉ có thể báo không bàn giao sau khi qua hạn chót dự án.',
        canConfirmComplete: true,
      );
    }
    return const WorkActionGuardResult(
      canReportNoShow: true,
      canConfirmComplete: true,
    );
  }

  final startsAt = workStartsAtUtc != null && workStartsAtUtc.isNotEmpty
      ? DateTime.tryParse(workStartsAtUtc)?.toUtc()
      : null;
  final endsAt = workEndsAtUtc != null && workEndsAtUtc.isNotEmpty
      ? DateTime.tryParse(workEndsAtUtc)?.toUtc()
      : null;
  final firstShiftEndsAt =
      firstShiftEndsAtUtc != null && firstShiftEndsAtUtc.isNotEmpty
          ? DateTime.tryParse(firstShiftEndsAtUtc)?.toUtc()
          : null;

  if (startsAt == null && endsAt == null && firstShiftEndsAt == null) {
    const reason = 'Chưa xác định được mốc thời gian ca làm việc.';
    return const WorkActionGuardResult(
      canReportNoShow: false,
      noShowDisabledReason: reason,
      canConfirmComplete: false,
      completeDisabledReason: reason,
    );
  }

  if (startsAt != null && now.isBefore(startsAt)) {
    const reason = 'Chưa đến giờ bắt đầu ca làm.';
    return const WorkActionGuardResult(
      canReportNoShow: false,
      noShowDisabledReason: reason,
      canConfirmComplete: false,
      completeDisabledReason: reason,
    );
  }

  if (endsAt != null && now.isAfter(endsAt.add(const Duration(hours: 72)))) {
    const reason = 'Đã quá 72 giờ kể từ khi kết thúc ca làm.';
    return const WorkActionGuardResult(
      canReportNoShow: false,
      noShowDisabledReason: reason,
      canConfirmComplete: false,
      completeDisabledReason: reason,
    );
  }

  // RecurringParttime: cho phép hoàn thành sớm ngay sau buổi làm đầu tiên (firstShiftEndsAtUtc)
  // SpecificShift: bắt buộc kết thúc ca (endsAt) mới cho hoàn thành
  final minCompleteAt = jobType == 2 ? (firstShiftEndsAt ?? endsAt) : endsAt;
  if (minCompleteAt != null && now.isBefore(minCompleteAt)) {
    return WorkActionGuardResult(
      canReportNoShow: true,
      canConfirmComplete: false,
      completeDisabledReason: jobType == 2
          ? 'Chỉ có thể xác nhận hoàn thành sau khi kết thúc buổi làm đầu tiên.'
          : 'Chỉ có thể xác nhận hoàn thành sau khi ca làm việc kết thúc.',
    );
  }

  return const WorkActionGuardResult(
    canReportNoShow: true,
    canConfirmComplete: true,
  );
}
/// Chuẩn hóa giới tính (int enum hoặc string) sang tiếng Việt hiển thị.
String? formatGenderVi(dynamic raw) {
  if (raw == null) return null;
  final s = raw.toString().trim().toUpperCase();
  if (s.isEmpty) return null;
  if (s == '0' || s == 'MALE' || s == 'NAM') return 'Nam';
  if (s == '1' || s == 'FEMALE' || s == 'NỮ' || s == 'NU') return 'Nữ';
  if (s == '2' || s == 'OTHER' || s == 'KHÁC' || s == 'KHAC') return 'Khác';
  return raw.toString().trim();
}

/// Chuyển mã statusReason hoặc câu audit tiếng Anh hệ thống sang mô tả tiếng Việt thân thiện (đồng bộ Web).
String? formatApplicationStatusReasonVi(String? reason, {String? reasonCode}) {
  final trimmed = reason?.trim() ?? '';
  final lower = trimmed.toLowerCase();

  // 1. Dịch các câu audit tiếng Anh mặc định do Backend sinh ra
  if (lower.contains('system expired the unanswered offer')) {
    return 'Hệ thống tự động hủy lời mời do ứng viên không phản hồi trước thời hạn.';
  }
  if (lower.contains('system completed the shift after 72 hours') ||
      lower.contains('system automatically marked the work shift as completed after 72 hours')) {
    return 'Hệ thống tự động xác nhận hoàn thành (sau 72 giờ kết thúc ca / lịch làm việc).';
  }
  if (lower.contains('recruiter confirmed that the candidate completed the scheduled work shift')) {
    return 'Nhà tuyển dụng đã xác nhận ứng viên hoàn thành ca làm việc theo đúng lịch.';
  }
  if (lower == 'rejected by recruiter.') {
    return 'Nhà tuyển dụng đã từ chối hồ sơ ứng tuyển.';
  }
  if (lower.startsWith('job offer issued;')) {
    return 'Đã gửi lời mời nhận việc và tạm giữ 1 vị trí cho ứng viên.';
  }
  if (lower.startsWith('job offer issued')) {
    return 'Đã gửi lời mời nhận việc cho ứng viên.';
  }

  // 2. Tra cứu mã code chuẩn (nếu reason trùng mã code hoặc trống)
  final codeKey = (trimmed.isNotEmpty ? trimmed : (reasonCode ?? '')).trim().toUpperCase();
  if (codeKey.isEmpty) return null;
  switch (codeKey) {
    case 'SHIFT_COMPLETED':
      return 'Đã hoàn thành ca làm việc theo đúng lịch hẹn.';
    case 'AUTO_COMPLETED_AFTER_72H':
      return 'Hệ thống tự động xác nhận hoàn thành (sau 72 giờ kết thúc ca).';
    case 'CANDIDATE_NO_SHOW':
      return 'Nhà tuyển dụng ghi nhận vắng mặt / không bàn giao công việc.';
    case 'OFFER_EXPIRED':
      return 'Lời mời nhận việc đã hết thời hạn phản hồi.';
    case 'CANCELLED_CONFLICT':
      return 'Hủy tự động do ứng viên đã chốt ca làm khác trùng khung giờ.';
    case 'RECRUITER_REJECTED':
      return 'Nhà tuyển dụng đã từ chối hồ sơ ứng tuyển.';
    case 'RECRUITER_SENT_OFFER':
    case 'RECRUITER_OFFERED':
    case 'OFFER_SENT':
      return 'Đã gửi lời mời nhận việc cho ứng viên.';
    case 'CANDIDATE_ACCEPTED':
    case 'OFFER_ACCEPTED':
    case 'OFFER_CONFIRMED':
    case 'JOBSEEKER_CONFIRMED':
      return 'Ứng viên đã đồng ý nhận việc.';
    case 'CANDIDATE_DECLINED':
    case 'OFFER_DECLINED':
      return 'Ứng viên đã từ chối lời mời nhận việc.';
    case 'JOBSEEKER_APPLIED':
      return 'Ứng viên đã nộp đơn ứng tuyển.';
    case 'MANUAL_WITHDRAWAL':
      return 'Ứng viên đã tự rút đơn ứng tuyển.';
    default:
      return trimmed.isNotEmpty ? trimmed : null;
  }
}
