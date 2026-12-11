String? _parseGender(dynamic value) {
  if (value == null) return null;
  if (value is num) {
    switch (value.toInt()) {
      case 0:
        return 'MALE';
      case 1:
        return 'FEMALE';
      case 2:
        return 'OTHER';
      default:
        return 'OTHER';
    }
  }
  final s = value.toString().trim().toUpperCase();
  if (s == '0') return 'MALE';
  if (s == '1') return 'FEMALE';
  if (s == '2') return 'OTHER';
  return s.isEmpty ? null : s;
}

/// Chuyển giới tính dạng chuẩn ('MALE'/'FEMALE'/'OTHER') sang enum int Backend (0/1/2).
int? genderToBackendInt(String? value) {
  final s = value?.trim().toUpperCase();
  if (s == null || s.isEmpty) return null;
  switch (s) {
    case 'MALE':
    case '0':
      return 0;
    case 'FEMALE':
    case '1':
      return 1;
    case 'OTHER':
    case '2':
      return 2;
    default:
      return null;
  }
}

String _parsePortfolioMediaType(dynamic value) {
  if (value == null) return 'IMAGE';
  if (value is num) {
    switch (value.toInt()) {
      case 1:
        return 'VIDEO';
      case 2:
        return 'LINK';
      default:
        return 'IMAGE';
    }
  }
  final s = value.toString().trim().toUpperCase();
  if (s == '1' || s == 'VIDEO') return 'VIDEO';
  if (s == '2' || s == 'LINK') return 'LINK';
  return 'IMAGE';
}

String _parseEmploymentType(dynamic value) {
  if (value == null) return 'PART_TIME';
  if (value is num) {
    switch (value.toInt()) {
      case 0:
        return 'FULL_TIME';
      case 1:
        return 'PART_TIME';
      case 2:
        return 'INTERNSHIP';
      case 3:
        return 'VOLUNTEER';
      case 4:
        return 'OTHER';
      default:
        return 'PART_TIME';
    }
  }
  final s = value.toString().trim().toUpperCase();
  if (s == '0') return 'FULL_TIME';
  if (s == '1') return 'PART_TIME';
  if (s == '2') return 'INTERNSHIP';
  if (s == '3') return 'VOLUNTEER';
  if (s == '4') return 'OTHER';
  return s.isEmpty ? 'PART_TIME' : s;
}

String? _parseProficiencyLevel(dynamic value) {
  if (value == null) return null;
  if (value is num) {
    switch (value.toInt()) {
      case 0:
        return 'BEGINNER';
      case 1:
        return 'INTERMEDIATE';
      case 2:
        return 'ADVANCED';
      default:
        return 'INTERMEDIATE';
    }
  }
  final s = value.toString().trim().toUpperCase();
  if (s == '0') return 'BEGINNER';
  if (s == '1') return 'INTERMEDIATE';
  if (s == '2') return 'ADVANCED';
  return s.isEmpty ? null : s;
}

class UserAuthDto {
  final String id;
  final String username;
  final String email;
  final String? fullName;
  final String role;
  final String accountStatus;
  final String? avatarUrl;
  final String? phoneNumber;
  final String? dateOfBirth;
  final String? gender;
  final bool isEmailVerified;

  UserAuthDto({
    required this.id,
    required this.username,
    required this.email,
    this.fullName,
    required this.role,
    required this.accountStatus,
    this.avatarUrl,
    this.phoneNumber,
    this.dateOfBirth,
    this.gender,
    this.isEmailVerified = false,
  });

  static const Set<String> allowedLoginRoles = {'JOBSEEKER', 'RECRUITER'};

  factory UserAuthDto.fromJson(Map<String, dynamic> json) {
    return UserAuthDto(
      id: (json['id'] ?? '').toString(),
      username: (json['username'] ?? '').toString(),
      email: (json['email'] ?? '').toString(),
      fullName: json['fullName'] as String?,
      role: (json['role'] ?? '').toString(),
      accountStatus: (json['accountStatus'] ?? 'ACTIVE').toString(),
      avatarUrl: json['avatarUrl'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
      dateOfBirth: json['dateOfBirth']?.toString(),
      gender: _parseGender(json['gender']),
      isEmailVerified: json['isEmailVerified'] as bool? ?? false,
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'username': username,
      'email': email,
      'fullName': fullName,
      'role': role,
      'accountStatus': accountStatus,
      'avatarUrl': avatarUrl,
      'phoneNumber': phoneNumber,
      'dateOfBirth': dateOfBirth,
      'gender': gender,
      'isEmailVerified': isEmailVerified,
    };
  }

  String get normalizedRole => role.trim().toUpperCase();
  bool get isJobSeeker => normalizedRole == 'JOBSEEKER';
  bool get isRecruiter => normalizedRole == 'RECRUITER';
  bool get isAllowedLoginRole => allowedLoginRoles.contains(normalizedRole);
}

class AuthTokensResultDto {
  final String accessToken;
  final String? refreshToken;
  final int expiresInSeconds;
  final UserAuthDto user;

  AuthTokensResultDto({
    required this.accessToken,
    this.refreshToken,
    required this.expiresInSeconds,
    required this.user,
  });

  factory AuthTokensResultDto.fromJson(Map<String, dynamic> json) {
    return AuthTokensResultDto(
      accessToken: (json['accessToken'] ?? '').toString(),
      refreshToken: json['refreshToken'] as String?,
      expiresInSeconds: json['expiresInSeconds'] as int? ?? 3600,
      user: UserAuthDto.fromJson(json['user'] as Map<String, dynamic>? ?? {}),
    );
  }
}

class PortfolioMediaDto {
  final int id;
  final String mediaType; // IMAGE, VIDEO, LINK
  final String mediaUrl;
  final String? caption;
  final int displayOrder;

  PortfolioMediaDto({
    required this.id,
    required this.mediaType,
    required this.mediaUrl,
    this.caption,
    this.displayOrder = 0,
  });

  factory PortfolioMediaDto.fromJson(Map<String, dynamic> json) {
    return PortfolioMediaDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      mediaType: _parsePortfolioMediaType(json['mediaType']),
      mediaUrl: (json['mediaUrl'] ?? '').toString(),
      caption: json['caption'] as String?,
      displayOrder: (json['displayOrder'] as num?)?.toInt() ?? 0,
    );
  }
}

class CurrentCvDto {
  final int id;
  final String? originalFileName;
  final DateTime? uploadedAtUtc;

  CurrentCvDto({
    required this.id,
    this.originalFileName,
    this.uploadedAtUtc,
  });

  factory CurrentCvDto.fromJson(Map<String, dynamic> json) {
    return CurrentCvDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      originalFileName: json['originalFileName'] as String?,
      uploadedAtUtc: json['uploadedAtUtc'] != null
          ? DateTime.tryParse(json['uploadedAtUtc'].toString())
          : null,
    );
  }
}

class WorkExperienceEvidenceDto {
  final int id;
  final String originalFileName;
  final String contentType;
  final DateTime? uploadedAtUtc;

  WorkExperienceEvidenceDto({
    required this.id,
    required this.originalFileName,
    required this.contentType,
    this.uploadedAtUtc,
  });

  factory WorkExperienceEvidenceDto.fromJson(Map<String, dynamic> json) {
    return WorkExperienceEvidenceDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      originalFileName: (json['originalFileName'] ?? '').toString(),
      contentType: (json['contentType'] ?? '').toString(),
      uploadedAtUtc: json['uploadedAtUtc'] != null
          ? DateTime.tryParse(json['uploadedAtUtc'].toString())
          : null,
    );
  }
}

class WorkExperienceDto {
  final int id;
  final String role;
  final String organization;
  final String employmentType;
  final String startDate;
  final String? endDate;
  final bool isCurrent;
  final String? recurringShift;
  final String? description;
  final String version;
  final List<WorkExperienceEvidenceDto> evidence;

  WorkExperienceDto({
    required this.id,
    required this.role,
    required this.organization,
    required this.employmentType,
    required this.startDate,
    this.endDate,
    required this.isCurrent,
    this.recurringShift,
    this.description,
    required this.version,
    this.evidence = const [],
  });

  factory WorkExperienceDto.fromJson(Map<String, dynamic> json) {
    final evidenceList = (json['evidence'] as List<dynamic>?)
            ?.map(
              (e) =>
                  WorkExperienceEvidenceDto.fromJson(e as Map<String, dynamic>),
            )
            .toList() ??
        [];
    return WorkExperienceDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      role: (json['role'] ?? '').toString(),
      organization: (json['organization'] ?? '').toString(),
      employmentType: _parseEmploymentType(json['employmentType']),
      startDate: (json['startDate'] ?? '').toString(),
      endDate: json['endDate']?.toString(),
      isCurrent: json['isCurrent'] as bool? ?? false,
      recurringShift: json['recurringShift'] as String?,
      description: json['description'] as String?,
      version: (json['version'] ?? '').toString(),
      evidence: evidenceList,
    );
  }
}

class PublicProfilePreviewDto {
  final String jobSeekerId;
  final String? displayName;
  final String? avatarUrl;
  final String? address;
  final String? selfIntroduction;
  final List<ProfileSkillDto> skills;
  final List<PortfolioMediaDto> portfolioMedia;
  final List<WorkExperienceDto> workExperiences;

  PublicProfilePreviewDto({
    required this.jobSeekerId,
    this.displayName,
    this.avatarUrl,
    this.address,
    this.selfIntroduction,
    this.skills = const [],
    this.portfolioMedia = const [],
    this.workExperiences = const [],
  });

  factory PublicProfilePreviewDto.fromJson(Map<String, dynamic> json) {
    return PublicProfilePreviewDto(
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      displayName: json['displayName'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      address: json['address'] as String?,
      selfIntroduction: json['selfIntroduction'] as String?,
      skills: (json['skills'] as List<dynamic>?)
              ?.map((e) => ProfileSkillDto.fromJson(e as Map<String, dynamic>))
              .toList() ??
          [],
      portfolioMedia: (json['portfolioMedia'] as List<dynamic>?)
              ?.map(
                (e) => PortfolioMediaDto.fromJson(e as Map<String, dynamic>),
              )
              .toList() ??
          [],
      workExperiences: (json['workExperiences'] as List<dynamic>?)
              ?.map(
                (e) => WorkExperienceDto.fromJson(e as Map<String, dynamic>),
              )
              .toList() ??
          [],
    );
  }
}

class JobSeekerProfileDto {
  final String jobSeekerId;
  final String? displayName;
  final String? avatarUrl;
  final String? address;
  final double? latitude;
  final double? longitude;
  final String? selfIntroduction;
  final List<ProfileSkillDto> skills;
  final bool hasEkycVerified;
  final List<PortfolioMediaDto> portfolioMedia;
  final CurrentCvDto? currentCv;
  final List<WorkExperienceDto> workExperiences;

  JobSeekerProfileDto({
    required this.jobSeekerId,
    this.displayName,
    this.avatarUrl,
    this.address,
    this.latitude,
    this.longitude,
    this.selfIntroduction,
    required this.skills,
    this.hasEkycVerified = false,
    this.portfolioMedia = const [],
    this.currentCv,
    this.workExperiences = const [],
  });

  factory JobSeekerProfileDto.fromJson(Map<String, dynamic> json) {
    final locationMap = json['location'] as Map<String, dynamic>?;
    final skillsList = (json['skills'] as List<dynamic>?)
            ?.map((e) => ProfileSkillDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final portfolioList = (json['portfolioMedia'] as List<dynamic>?)
            ?.map((e) => PortfolioMediaDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final expList = (json['workExperiences'] as List<dynamic>?)
            ?.map((e) => WorkExperienceDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final cvMap = json['currentCv'] as Map<String, dynamic>?;

    return JobSeekerProfileDto(
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      displayName: json['displayName'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      address: json['address'] as String?,
      latitude: (locationMap?['latitude'] as num?)?.toDouble(),
      longitude: (locationMap?['longitude'] as num?)?.toDouble(),
      selfIntroduction: json['selfIntroduction'] as String?,
      skills: skillsList,
      hasEkycVerified: json['hasEkycVerified'] as bool? ?? false,
      portfolioMedia: portfolioList,
      currentCv: cvMap != null ? CurrentCvDto.fromJson(cvMap) : null,
      workExperiences: expList,
    );
  }
}

class ProfileSkillDto {
  final int skillId;
  final String name;
  final String? proficiencyLevel;

  ProfileSkillDto({
    required this.skillId,
    required this.name,
    this.proficiencyLevel,
  });

  factory ProfileSkillDto.fromJson(Map<String, dynamic> json) {
    return ProfileSkillDto(
      skillId: (json['skillId'] as num?)?.toInt() ?? 0,
      name: (json['name'] ?? '').toString(),
      proficiencyLevel: _parseProficiencyLevel(json['proficiencyLevel']),
    );
  }
}

class SeekerReviewsSummaryDto {
  final double? averageRating;
  final int totalReviewsCount;
  final bool isEligibleForAiScreening;
  final int completedCountAllTime;
  final int noShowCountLast12Months;
  final int visibleCount;
  final int disputedCount;
  final int hiddenCount;

  const SeekerReviewsSummaryDto({
    this.averageRating,
    this.totalReviewsCount = 0,
    this.isEligibleForAiScreening = false,
    this.completedCountAllTime = 0,
    this.noShowCountLast12Months = 0,
    this.visibleCount = 0,
    this.disputedCount = 0,
    this.hiddenCount = 0,
  });

  factory SeekerReviewsSummaryDto.fromJson(Map<String, dynamic> json) {
    return SeekerReviewsSummaryDto(
      averageRating: (json['averageRating'] as num?)?.toDouble(),
      totalReviewsCount: (json['totalReviewsCount'] as num?)?.toInt() ?? 0,
      isEligibleForAiScreening: json['isEligibleForAiScreening'] as bool? ?? false,
      completedCountAllTime: (json['completedCountAllTime'] as num?)?.toInt() ?? 0,
      noShowCountLast12Months: (json['noShowCountLast12Months'] as num?)?.toInt() ?? 0,
      visibleCount: (json['visibleCount'] as num?)?.toInt() ?? 0,
      disputedCount: (json['disputedCount'] as num?)?.toInt() ?? 0,
      hiddenCount: (json['hiddenCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class SeekerReviewDto {
  final int id;
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final int jobType;
  final bool isRemote;
  final String? companyName;
  final String? recruiterName;
  final bool isCompanyVerified;
  final int rating;
  final String? comment;
  final DateTime? createdAtUtc;
  final bool isHidden;
  final String disputeStatus;
  final int? disputeReportId;
  final String? disputeResolutionNote;
  final bool canReport;

  bool get isProjectDeadline => jobType == 3;
  bool get isDisputedActive =>
      !isHidden && (disputeStatus == 'PENDING' || disputeStatus == 'IN_REVIEW');

  SeekerReviewDto({
    required this.id,
    required this.applicationId,
    required this.jobId,
    required this.jobTitle,
    this.jobType = 1,
    this.isRemote = false,
    this.companyName,
    this.recruiterName,
    this.isCompanyVerified = false,
    required this.rating,
    this.comment,
    this.createdAtUtc,
    this.isHidden = false,
    this.disputeStatus = 'NONE',
    this.disputeReportId,
    this.disputeResolutionNote,
    this.canReport = false,
  });

  factory SeekerReviewDto.fromJson(Map<String, dynamic> json) {
    int parseJobType(dynamic raw) {
      if (raw is num) return raw.toInt();
      final s = (raw ?? '').toString().trim().toUpperCase();
      if (s == '3' || s == 'PROJECTDEADLINE' || s == 'PROJECT_DEADLINE') return 3;
      if (s == '2' || s == 'RECURRINGPARTTIME' || s == 'RECURRING_PARTTIME') return 2;
      return 1;
    }

    return SeekerReviewDto(
      id: (json['reviewId'] as num?)?.toInt() ?? (json['id'] as num?)?.toInt() ?? 0,
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobType: parseJobType(json['jobType']),
      isRemote: json['isRemote'] as bool? ?? false,
      companyName: json['companyName'] as String?,
      recruiterName: json['recruiterName'] as String?,
      isCompanyVerified: json['isCompanyVerified'] as bool? ?? false,
      rating: (json['rating'] as num?)?.toInt() ?? 0,
      comment: json['comment'] as String?,
      createdAtUtc: json['createdAtUtc'] != null
          ? DateTime.tryParse(json['createdAtUtc'].toString())
          : null,
      isHidden: json['isHidden'] as bool? ?? false,
      disputeStatus: (json['disputeStatus'] ?? 'NONE').toString().toUpperCase(),
      disputeReportId: (json['disputeReportId'] as num?)?.toInt(),
      disputeResolutionNote: json['disputeResolutionNote'] as String?,
      canReport: json['canReport'] as bool? ?? false,
    );
  }
}
