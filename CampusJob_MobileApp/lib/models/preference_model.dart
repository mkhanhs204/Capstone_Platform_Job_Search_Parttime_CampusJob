class CategoryOptionDto {
  final int categoryId;
  final String name;
  final String? description;
  final int totalActiveJobs;

  CategoryOptionDto({
    required this.categoryId,
    required this.name,
    this.description,
    this.totalActiveJobs = 0,
  });

  factory CategoryOptionDto.fromJson(Map<String, dynamic> json) {
    return CategoryOptionDto(
      categoryId: (json['categoryId'] ?? json['id'] as num?)?.toInt() ?? 0,
      name: (json['name'] ?? '').toString(),
      description: json['description'] as String?,
      totalActiveJobs: (json['totalActiveJobs'] as num?)?.toInt() ?? 0,
    );
  }
}

class PreferredCategoryItemDto {
  final int categoryId;
  final String categoryName;

  PreferredCategoryItemDto({
    required this.categoryId,
    required this.categoryName,
  });

  factory PreferredCategoryItemDto.fromJson(Map<String, dynamic> json) {
    return PreferredCategoryItemDto(
      categoryId: (json['categoryId'] as num?)?.toInt() ?? 0,
      categoryName: (json['categoryName'] ?? '').toString(),
    );
  }
}

class JobSeekerPreferencesDto {
  final String jobSeekerId;
  final num? expectedSalaryMin;
  final double maxDistanceKm;
  final double weightDistance;
  final double weightSalary;
  final double weightCategory;
  final double weightSchedule;
  final bool highMatchAlertEnabled;
  final int highMatchAlertThreshold;
  final List<PreferredCategoryItemDto> preferredCategories;
  final List<CategoryOptionDto> availableCategories;

  JobSeekerPreferencesDto({
    required this.jobSeekerId,
    this.expectedSalaryMin,
    required this.maxDistanceKm,
    required this.weightDistance,
    required this.weightSalary,
    required this.weightCategory,
    this.weightSchedule = 1.0,
    this.highMatchAlertEnabled = false,
    this.highMatchAlertThreshold = 80,
    required this.preferredCategories,
    required this.availableCategories,
  });

  factory JobSeekerPreferencesDto.fromJson(Map<String, dynamic> json) {
    final preferred = (json['preferredCategories'] as List<dynamic>?)
            ?.map((e) =>
                PreferredCategoryItemDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final available = (json['availableCategories'] as List<dynamic>?)
            ?.map((e) => CategoryOptionDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];

    return JobSeekerPreferencesDto(
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      expectedSalaryMin: json['expectedSalaryMin'] as num?,
      maxDistanceKm: (json['maxDistanceKm'] as num?)?.toDouble() ?? 10.0,
      weightDistance: (json['weightDistance'] as num?)?.toDouble() ?? 1.0,
      weightSalary: (json['weightSalary'] as num?)?.toDouble() ?? 1.0,
      weightCategory: (json['weightCategory'] as num?)?.toDouble() ?? 1.0,
      weightSchedule: (json['weightSchedule'] as num?)?.toDouble() ?? 1.0,
      highMatchAlertEnabled: json['highMatchAlertEnabled'] as bool? ?? false,
      highMatchAlertThreshold:
          (json['highMatchAlertThreshold'] as num?)?.toInt() ?? 80,
      preferredCategories: preferred,
      availableCategories: available,
    );
  }
}
