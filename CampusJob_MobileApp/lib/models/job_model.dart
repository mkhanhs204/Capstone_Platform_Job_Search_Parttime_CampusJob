import 'shift_model.dart';

String? parseSalaryTypeValue(dynamic val) {
  if (val == null) return null;
  if (val is int) {
    switch (val) {
      case 0:
        return 'HOURLY';
      case 1:
        return 'SHIFT';
      case 2:
        return 'DAILY';
      case 3:
        return 'MONTHLY';
      case 4:
        return 'PROJECT';
    }
  }
  return val.toString();
}

int parseJobTypeInt(dynamic val) {
  if (val == null) return 1;
  if (val is int) return val;
  final s = val.toString().trim().toUpperCase();
  if (s == '2' || s == 'RECURRING_PARTTIME' || s == 'RECURRINGPARTTIME') {
    return 2;
  }
  if (s == '3' || s == 'PROJECT_DEADLINE' || s == 'PROJECTDEADLINE') {
    return 3;
  }
  return 1;
}

class JobRecurringShiftDto {
  final int id;
  final int jobId;
  final String shiftName;
  final String daysOfWeek;
  final String startTime;
  final String endTime;
  final String startDate;
  final String endDate;
  final int vacancies;
  final int confirmedCount;
  final int activeOfferedCount;
  final int availableVacancies;
  final int totalApplications;

  JobRecurringShiftDto({
    required this.id,
    this.jobId = 0,
    required this.shiftName,
    required this.daysOfWeek,
    required this.startTime,
    required this.endTime,
    required this.startDate,
    required this.endDate,
    required this.vacancies,
    this.confirmedCount = 0,
    this.activeOfferedCount = 0,
    this.availableVacancies = 0,
    this.totalApplications = 0,
  });

  factory JobRecurringShiftDto.fromJson(Map<String, dynamic> json) {
    final vac = (json['vacancies'] as num?)?.toInt() ?? 0;
    final conf = (json['confirmedCount'] as num?)?.toInt() ?? 0;
    final avail = (json['availableVacancies'] as num?)?.toInt() ?? (vac - conf).clamp(0, vac);
    return JobRecurringShiftDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      shiftName: (json['shiftName'] ?? 'Nhóm ca cố định').toString(),
      daysOfWeek: (json['daysOfWeek'] ?? '[]').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      startDate: (json['startDate'] ?? '').toString(),
      endDate: (json['endDate'] ?? '').toString(),
      vacancies: vac,
      confirmedCount: conf,
      activeOfferedCount: (json['activeOfferedCount'] as num?)?.toInt() ?? 0,
      availableVacancies: avail,
      totalApplications: (json['totalApplications'] as num?)?.toInt() ?? 0,
    );
  }
}

class ScoreExplanationDto {
  final double totalScore;
  final double distanceScore;
  final double salaryScore;
  final double categoryScore;
  final double scheduleScore;
  final List<String> highlights;
  final bool isDistanceApplicable;
  final bool isScheduleApplicable;
  final bool isSalaryApplicable;
  final bool isCategoryApplicable;
  final bool isSeekerLocationMissing;
  final bool isSeekerScheduleMissing;

  const ScoreExplanationDto({
    required this.totalScore,
    required this.distanceScore,
    required this.salaryScore,
    required this.categoryScore,
    required this.scheduleScore,
    this.highlights = const [],
    this.isDistanceApplicable = true,
    this.isScheduleApplicable = true,
    this.isSalaryApplicable = true,
    this.isCategoryApplicable = true,
    this.isSeekerLocationMissing = false,
    this.isSeekerScheduleMissing = false,
  });

  factory ScoreExplanationDto.fromJson(Map<String, dynamic> json) {
    return ScoreExplanationDto(
      totalScore: (json['totalScore'] as num?)?.toDouble() ?? 0.0,
      distanceScore: (json['distanceScore'] as num?)?.toDouble() ?? 0.0,
      salaryScore: (json['salaryScore'] as num?)?.toDouble() ?? 0.0,
      categoryScore: (json['categoryScore'] as num?)?.toDouble() ?? 0.0,
      scheduleScore: (json['scheduleScore'] as num?)?.toDouble() ?? 1.0,
      highlights: (json['highlights'] as List<dynamic>?)
              ?.map((e) => e.toString())
              .where((e) => e.trim().isNotEmpty)
              .toList() ??
          const [],
      isDistanceApplicable: json['isDistanceApplicable'] as bool? ?? true,
      isScheduleApplicable: json['isScheduleApplicable'] as bool? ?? true,
      isSalaryApplicable: json['isSalaryApplicable'] as bool? ?? true,
      isCategoryApplicable: json['isCategoryApplicable'] as bool? ?? true,
      isSeekerLocationMissing:
          json['isSeekerLocationMissing'] as bool? ?? false,
      isSeekerScheduleMissing:
          json['isSeekerScheduleMissing'] as bool? ?? false,
    );
  }
}

class JobSummaryDto {
  final int id;
  final String title;
  final String companyName;
  final String? companyAvatarUrl;
  final String? coverImageUrl;
  final int categoryId;
  final String categoryName;
  final String address;
  final double latitude;
  final double longitude;
  final num? salaryPerHour;
  final String? salaryType;
  final num? salary;
  final String? salaryDisplay;
  final bool urgent;
  final double? distanceKm;
  final String? nextWorkDate;
  final String? nextStartTime;
  final String? nextEndTime;
  final int availableShiftsCount;
  final double? matchScore;
  final List<String> matchHighlights;
  final ScoreExplanationDto? scoreExplanation;
  bool isSaved;
  final bool isCompanyVerified;
  final String? verifiedEmployerType;
  final String? verificationBadgeLabel;
  final int jobType;
  final bool isRemote;
  final String? deadline;
  final String? createdAtUtc;
  final String? jobStatus;
  final bool isExpired;
  final bool isHidden;
  final bool? isAvailable;
  final String? savedAtUtc;

  bool get isUnavailableSavedJob {
    final normalizedStatus = jobStatus?.trim().toUpperCase();
    final isNonOpen =
        normalizedStatus != null && normalizedStatus.isNotEmpty && normalizedStatus != 'OPEN';
    return isExpired || isNonOpen || isHidden || isAvailable == false;
  }

  String get unavailableSavedJobLabel {
    final normalizedStatus = jobStatus?.trim().toUpperCase();
    if (isExpired || normalizedStatus == 'EXPIRED') return 'Đã hết hạn';
    if (normalizedStatus != null && normalizedStatus.isNotEmpty && normalizedStatus != 'OPEN') {
      return 'Đã đóng tuyển';
    }
    return 'Đang tạm ẩn';
  }

  JobSummaryDto({
    required this.id,
    required this.title,
    required this.companyName,
    this.companyAvatarUrl,
    this.coverImageUrl,
    required this.categoryId,
    required this.categoryName,
    required this.address,
    required this.latitude,
    required this.longitude,
    this.salaryPerHour,
    this.salaryType,
    this.salary,
    this.salaryDisplay,
    required this.urgent,
    this.distanceKm,
    this.nextWorkDate,
    this.nextStartTime,
    this.nextEndTime,
    required this.availableShiftsCount,
    this.matchScore,
    this.matchHighlights = const [],
    this.scoreExplanation,
    this.isSaved = false,
    this.isCompanyVerified = false,
    this.verifiedEmployerType,
    this.verificationBadgeLabel,
    this.jobType = 1,
    this.isRemote = false,
    this.deadline,
    this.createdAtUtc,
    this.jobStatus,
    this.isExpired = false,
    this.isHidden = false,
    this.isAvailable,
    this.savedAtUtc,
  });

  JobSummaryDto copyWith({
    double? matchScore,
    List<String>? matchHighlights,
    ScoreExplanationDto? scoreExplanation,
    bool? isSaved,
  }) {
    return JobSummaryDto(
      id: id,
      title: title,
      companyName: companyName,
      companyAvatarUrl: companyAvatarUrl,
      coverImageUrl: coverImageUrl,
      categoryId: categoryId,
      categoryName: categoryName,
      address: address,
      latitude: latitude,
      longitude: longitude,
      salaryPerHour: salaryPerHour,
      salaryType: salaryType,
      salary: salary,
      salaryDisplay: salaryDisplay,
      urgent: urgent,
      distanceKm: distanceKm,
      nextWorkDate: nextWorkDate,
      nextStartTime: nextStartTime,
      nextEndTime: nextEndTime,
      availableShiftsCount: availableShiftsCount,
      matchScore: matchScore ?? this.matchScore,
      matchHighlights: matchHighlights ?? this.matchHighlights,
      scoreExplanation: scoreExplanation ?? this.scoreExplanation,
      isSaved: isSaved ?? this.isSaved,
      isCompanyVerified: isCompanyVerified,
      verifiedEmployerType: verifiedEmployerType,
      verificationBadgeLabel: verificationBadgeLabel,
      jobType: jobType,
      isRemote: isRemote,
      deadline: deadline,
      createdAtUtc: createdAtUtc,
      jobStatus: jobStatus,
      isExpired: isExpired,
      isHidden: isHidden,
      isAvailable: isAvailable,
      savedAtUtc: savedAtUtc,
    );
  }

  factory JobSummaryDto.fromJson(Map<String, dynamic> json) {
    final expJson = json['explanation'] as Map<String, dynamic>?;
    final explanation =
        expJson != null ? ScoreExplanationDto.fromJson(expJson) : null;
    return JobSummaryDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAvatarUrl: json['companyAvatarUrl'] as String?,
      coverImageUrl: json['coverImageUrl'] as String?,
      categoryId: (json['categoryId'] as num?)?.toInt() ?? 0,
      categoryName: (json['categoryName'] ?? 'Chưa phân loại').toString(),
      address: (json['address'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      salaryPerHour: json['salaryPerHour'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      distanceKm: (json['distanceKm'] as num?)?.toDouble(),
      nextWorkDate: json['nextWorkDate'] as String?,
      nextStartTime: json['nextStartTime'] as String?,
      nextEndTime: json['nextEndTime'] as String?,
      availableShiftsCount: (json['availableShiftsCount'] as num?)?.toInt() ?? 0,
      matchScore: (json['matchScore'] as num?)?.toDouble(),
      matchHighlights: explanation?.highlights ?? const [],
      scoreExplanation: explanation,
      isSaved: json['isSaved'] as bool? ?? false,
      isCompanyVerified: json['isCompanyVerified'] as bool? ?? false,
      verifiedEmployerType: json['verifiedEmployerType'] as String?,
      verificationBadgeLabel: json['verificationBadgeLabel'] as String?,
      jobType: parseJobTypeInt(json['jobType']),
      isRemote: json['isRemote'] as bool? ?? false,
      deadline: json['deadline'] as String?,
      createdAtUtc: json['createdAtUtc'] as String?,
      jobStatus: json['jobStatus'] as String? ?? json['status'] as String?,
      isExpired: json['isExpired'] as bool? ?? false,
      isHidden: json['isHidden'] as bool? ?? false,
      isAvailable: json['isAvailable'] as bool?,
      savedAtUtc: json['savedAtUtc'] as String?,
    );
  }
}

class RecruiterSummaryDto {
  final String id;
  final String companyName;
  final String? companyAddress;
  final String? avatarUrl;
  final bool isVerified;
  final String? verifiedEmployerType;
  final String? verificationBadgeLabel;

  RecruiterSummaryDto({
    required this.id,
    required this.companyName,
    this.companyAddress,
    this.avatarUrl,
    this.isVerified = false,
    this.verifiedEmployerType,
    this.verificationBadgeLabel,
  });

  factory RecruiterSummaryDto.fromJson(Map<String, dynamic> json) {
    return RecruiterSummaryDto(
      id: (json['id'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAddress: json['companyAddress'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      isVerified: json['isVerified'] as bool? ?? false,
      verifiedEmployerType: json['verifiedEmployerType'] as String?,
      verificationBadgeLabel: json['verificationBadgeLabel'] as String?,
    );
  }
}

class JobSkillDto {
  final int skillId;
  final String skillName;
  final String? minimumLevel;

  JobSkillDto({
    required this.skillId,
    required this.skillName,
    this.minimumLevel,
  });

  factory JobSkillDto.fromJson(Map<String, dynamic> json) {
    return JobSkillDto(
      skillId: (json['skillId'] as num?)?.toInt() ?? 0,
      skillName: (json['skillName'] ?? '').toString(),
      minimumLevel: json['minimumLevel'] as String?,
    );
  }
}

class JobCriterionDto {
  final int id;
  final String criterionName;
  final String criterionValue;
  final bool isRequired;

  /// RECRUITER: nhà tuyển dụng tự xem, không có kết quả chấm để lọc.
  final String evaluatedBy;

  JobCriterionDto({
    required this.id,
    required this.criterionName,
    required this.criterionValue,
    required this.isRequired,
    this.evaluatedBy = 'AI',
  });

  factory JobCriterionDto.fromJson(Map<String, dynamic> json) {
    return JobCriterionDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      criterionName: (json['criterionName'] ?? '').toString(),
      criterionValue: (json['criterionValue'] ?? '').toString(),
      isRequired: json['isRequired'] as bool? ?? false,
      evaluatedBy: (json['evaluatedBy'] ?? 'AI').toString().toUpperCase(),
    );
  }
}

class JobDetailDto {
  final int id;
  final String title;
  final String description;
  final String? requirements;
  final bool urgent;
  final String address;
  final double latitude;
  final double longitude;
  final num? salaryPerHour;
  final String? salaryType;
  final num? salary;
  final String? salaryDisplay;
  final String? createdAtUtc;
  final String? expiredAtUtc;
  final int categoryId;
  final String categoryName;
  final RecruiterSummaryDto recruiter;
  final List<JobShiftDetailDto> shifts;
  final List<JobRecurringShiftDto> recurringShifts;
  final List<JobSkillDto> requiredSkills;
  final List<JobCriterionDto> candidateCriteria;
  final int jobType;
  final int vacancies;
  final int remainingVacancies;
  final String? deadline;
  final bool isRemote;
  final String? coverImageUrl;
  bool isSaved;
  final bool hasApplied;

  JobDetailDto({
    required this.id,
    required this.title,
    required this.description,
    this.requirements,
    required this.urgent,
    required this.address,
    required this.latitude,
    required this.longitude,
    this.salaryPerHour,
    this.salaryType,
    this.salary,
    this.salaryDisplay,
    this.createdAtUtc,
    this.expiredAtUtc,
    required this.categoryId,
    required this.categoryName,
    required this.recruiter,
    required this.shifts,
    this.recurringShifts = const [],
    required this.requiredSkills,
    required this.candidateCriteria,
    this.jobType = 1,
    this.vacancies = 1,
    this.remainingVacancies = 1,
    this.deadline,
    this.isRemote = false,
    this.coverImageUrl,
    this.isSaved = false,
    this.hasApplied = false,
  });

  factory JobDetailDto.fromJson(Map<String, dynamic> json) {
    final shiftsList = (json['shifts'] as List<dynamic>?)
            ?.map((e) => JobShiftDetailDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final recurringList = (json['recurringShifts'] as List<dynamic>?)
            ?.map((e) => JobRecurringShiftDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final skillsList = (json['requiredSkills'] as List<dynamic>?)
            ?.map((e) => JobSkillDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final criteriaList = (json['candidateCriteria'] as List<dynamic>?)
            ?.map((e) => JobCriterionDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];

    return JobDetailDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      description: (json['description'] ?? '').toString(),
      requirements: json['requirements'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      address: (json['address'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      salaryPerHour: json['salaryPerHour'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      createdAtUtc: json['createdAtUtc'] as String?,
      expiredAtUtc: json['expiredAtUtc'] as String?,
      categoryId: (json['categoryId'] as num?)?.toInt() ?? 0,
      categoryName: (json['categoryName'] ?? 'Khác').toString(),
      recruiter: RecruiterSummaryDto.fromJson(
          json['recruiter'] as Map<String, dynamic>? ?? {}),
      shifts: shiftsList,
      recurringShifts: recurringList,
      requiredSkills: skillsList,
      candidateCriteria: criteriaList,
      jobType: parseJobTypeInt(json['jobType']),
      vacancies: (json['vacancies'] as num?)?.toInt() ?? 1,
      remainingVacancies: (json['remainingVacancies'] as num?)?.toInt() ?? 1,
      deadline: json['deadline'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
      coverImageUrl: json['coverImageUrl'] as String?,
      isSaved: json['isSaved'] as bool? ?? false,
      hasApplied: json['hasApplied'] as bool? ?? false,
    );
  }
}

class MatchingJobDto {
  final int jobId;
  final String title;
  final String companyName;
  final String category;
  final num salaryPerHour;
  final String? salaryType;
  final num? salary;
  final String? salaryDisplay;
  final double distanceKm;
  final double matchScore;
  final List<String> highlights;
  final ScoreExplanationDto? explanation;
  final bool urgent;
  final String? address;
  final String? companyAvatarUrl;
  final int availableShiftsCount;
  final int jobType;
  final bool isRemote;
  final String? nextStartTime;
  final String? nextEndTime;
  final String? deadline;
  final bool isCompanyVerified;
  final String? verifiedEmployerType;
  final String? verificationBadgeLabel;

  MatchingJobDto({
    required this.jobId,
    required this.title,
    required this.companyName,
    required this.category,
    required this.salaryPerHour,
    this.salaryType,
    this.salary,
    this.salaryDisplay,
    required this.distanceKm,
    required this.matchScore,
    required this.highlights,
    this.explanation,
    this.urgent = false,
    this.address,
    this.companyAvatarUrl,
    this.availableShiftsCount = 0,
    this.jobType = 1,
    this.isRemote = false,
    this.nextStartTime,
    this.nextEndTime,
    this.deadline,
    this.isCompanyVerified = false,
    this.verifiedEmployerType,
    this.verificationBadgeLabel,
  });

  JobSummaryDto toJobSummary({required bool isSaved}) {
    return JobSummaryDto(
      id: jobId,
      title: title,
      companyName: companyName,
      companyAvatarUrl: companyAvatarUrl,
      categoryId: 0,
      categoryName: category.isNotEmpty ? category : 'Gợi ý',
      address: address ?? '',
      latitude: 0,
      longitude: 0,
      salaryPerHour: salaryPerHour,
      salaryType: salaryType,
      salary: salary,
      salaryDisplay: salaryDisplay,
      urgent: urgent,
      distanceKm: isRemote ? null : distanceKm,
      nextStartTime: nextStartTime,
      nextEndTime: nextEndTime,
      availableShiftsCount: availableShiftsCount,
      matchScore: matchScore,
      matchHighlights: highlights,
      scoreExplanation: explanation,
      isSaved: isSaved,
      isCompanyVerified: isCompanyVerified,
      verifiedEmployerType: verifiedEmployerType,
      verificationBadgeLabel: verificationBadgeLabel,
      jobType: jobType,
      isRemote: isRemote,
      deadline: deadline,
    );
  }

  factory MatchingJobDto.fromJson(Map<String, dynamic> json) {
    final expJson = json['explanation'] as Map<String, dynamic>?;
    final explanation =
        expJson != null ? ScoreExplanationDto.fromJson(expJson) : null;
    final highlightsList = explanation?.highlights ?? const <String>[];

    return MatchingJobDto(
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      category: (json['category'] ?? '').toString(),
      salaryPerHour: json['salaryPerHour'] as num? ?? 0,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      distanceKm: (json['distanceKm'] as num?)?.toDouble() ?? 0.0,
      matchScore: (json['matchScore'] as num?)?.toDouble() ?? 0.0,
      highlights: highlightsList,
      explanation: explanation,
      urgent: json['urgent'] as bool? ?? false,
      address: json['address'] as String?,
      companyAvatarUrl: json['companyAvatarUrl'] as String?,
      availableShiftsCount: (json['availableShiftsCount'] as num?)?.toInt() ?? 0,
      jobType: parseJobTypeInt(json['jobType']),
      isRemote: json['isRemote'] as bool? ?? false,
      nextStartTime: json['nextStartTime'] as String?,
      nextEndTime: json['nextEndTime'] as String?,
      deadline: json['deadline'] as String?,
      isCompanyVerified: json['isCompanyVerified'] as bool? ?? false,
      verifiedEmployerType: json['verifiedEmployerType'] as String?,
      verificationBadgeLabel: json['verificationBadgeLabel'] as String?,
    );
  }
}
