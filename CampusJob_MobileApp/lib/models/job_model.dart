import 'shift_model.dart';

class JobSummaryDto {
  final int id;
  final String title;
  final String companyName;
  final String? companyAvatarUrl;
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
  bool isSaved;
  final String? createdAtUtc;

  JobSummaryDto({
    required this.id,
    required this.title,
    required this.companyName,
    this.companyAvatarUrl,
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
    this.isSaved = false,
    this.createdAtUtc,
  });

  factory JobSummaryDto.fromJson(Map<String, dynamic> json) {
    return JobSummaryDto(
      id: json['id'] as int? ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAvatarUrl: json['companyAvatarUrl'] as String?,
      categoryId: json['categoryId'] as int? ?? 0,
      categoryName: (json['categoryName'] ?? 'Chưa phân loại').toString(),
      address: (json['address'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      salaryPerHour: json['salaryPerHour'] as num?,
      salaryType: json['salaryType'] as String?,
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      distanceKm: (json['distanceKm'] as num?)?.toDouble(),
      nextWorkDate: json['nextWorkDate'] as String?,
      nextStartTime: json['nextStartTime'] as String?,
      nextEndTime: json['nextEndTime'] as String?,
      availableShiftsCount: json['availableShiftsCount'] as int? ?? 0,
      matchScore: (json['matchScore'] as num?)?.toDouble(),
      isSaved: json['isSaved'] as bool? ?? false,
      createdAtUtc: json['createdAtUtc'] as String?,
    );
  }
}

class RecruiterSummaryDto {
  final String id;
  final String companyName;
  final String? companyAddress;
  final String? avatarUrl;

  RecruiterSummaryDto({
    required this.id,
    required this.companyName,
    this.companyAddress,
    this.avatarUrl,
  });

  factory RecruiterSummaryDto.fromJson(Map<String, dynamic> json) {
    return RecruiterSummaryDto(
      id: (json['id'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyAddress: json['companyAddress'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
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
      skillId: json['skillId'] as int? ?? 0,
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

  JobCriterionDto({
    required this.id,
    required this.criterionName,
    required this.criterionValue,
    required this.isRequired,
  });

  factory JobCriterionDto.fromJson(Map<String, dynamic> json) {
    return JobCriterionDto(
      id: json['id'] as int? ?? 0,
      criterionName: (json['criterionName'] ?? '').toString(),
      criterionValue: (json['criterionValue'] ?? '').toString(),
      isRequired: json['isRequired'] as bool? ?? false,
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
  final List<JobSkillDto> requiredSkills;
  final List<JobCriterionDto> candidateCriteria;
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
    required this.requiredSkills,
    required this.candidateCriteria,
    this.isSaved = false,
    this.hasApplied = false,
  });

  factory JobDetailDto.fromJson(Map<String, dynamic> json) {
    final shiftsList = (json['shifts'] as List<dynamic>?)
            ?.map((e) => JobShiftDetailDto.fromJson(e as Map<String, dynamic>))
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
      id: json['id'] as int? ?? 0,
      title: (json['title'] ?? '').toString(),
      description: (json['description'] ?? '').toString(),
      requirements: json['requirements'] as String?,
      urgent: json['urgent'] as bool? ?? false,
      address: (json['address'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      salaryPerHour: json['salaryPerHour'] as num?,
      salaryType: json['salaryType'] as String?,
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      createdAtUtc: json['createdAtUtc'] as String?,
      expiredAtUtc: json['expiredAtUtc'] as String?,
      categoryId: json['categoryId'] as int? ?? 0,
      categoryName: (json['categoryName'] ?? 'Khác').toString(),
      recruiter: RecruiterSummaryDto.fromJson(
          json['recruiter'] as Map<String, dynamic>? ?? {}),
      shifts: shiftsList,
      requiredSkills: skillsList,
      candidateCriteria: criteriaList,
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
  });

  factory MatchingJobDto.fromJson(Map<String, dynamic> json) {
    final explanation = json['explanation'] as Map<String, dynamic>?;
    final highlightsList = (explanation?['highlights'] as List<dynamic>?)
            ?.map((e) => e.toString())
            .toList() ??
        [];

    return MatchingJobDto(
      jobId: json['jobId'] as int? ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      category: (json['category'] ?? '').toString(),
      salaryPerHour: json['salaryPerHour'] as num? ?? 0,
      salaryType: json['salaryType'] as String?,
      salary: json['salary'] as num?,
      salaryDisplay: json['salaryDisplay'] as String?,
      distanceKm: (json['distanceKm'] as num?)?.toDouble() ?? 0.0,
      matchScore: (json['matchScore'] as num?)?.toDouble() ?? 0.0,
      highlights: highlightsList,
    );
  }
}
