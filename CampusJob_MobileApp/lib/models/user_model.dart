class UserAuthDto {
  final String id;
  final String username;
  final String email;
  final String? fullName;
  final String role;
  final String accountStatus;
  final String? avatarUrl;
  final String? phoneNumber;

  UserAuthDto({
    required this.id,
    required this.username,
    required this.email,
    this.fullName,
    required this.role,
    required this.accountStatus,
    this.avatarUrl,
    this.phoneNumber,
  });

  factory UserAuthDto.fromJson(Map<String, dynamic> json) {
    return UserAuthDto(
      id: (json['id'] ?? '').toString(),
      username: (json['username'] ?? '').toString(),
      email: (json['email'] ?? '').toString(),
      fullName: json['fullName'] as String?,
      role: (json['role'] ?? 'JOBSEEKER').toString(),
      accountStatus: (json['accountStatus'] ?? 'ACTIVE').toString(),
      avatarUrl: json['avatarUrl'] as String?,
      phoneNumber: json['phoneNumber'] as String?,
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
    };
  }

  bool get isJobSeeker => role.toUpperCase() == 'JOBSEEKER';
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

class JobSeekerProfileDto {
  final String jobSeekerId;
  final String? displayName;
  final String? avatarUrl;
  final String? address;
  final double? latitude;
  final double? longitude;
  final String? selfIntroduction;
  final String profileVisibility;
  final List<ProfileSkillDto> skills;
  final bool hasEkycVerified;

  JobSeekerProfileDto({
    required this.jobSeekerId,
    this.displayName,
    this.avatarUrl,
    this.address,
    this.latitude,
    this.longitude,
    this.selfIntroduction,
    required this.profileVisibility,
    required this.skills,
    this.hasEkycVerified = false,
  });

  factory JobSeekerProfileDto.fromJson(Map<String, dynamic> json) {
    final locationMap = json['location'] as Map<String, dynamic>?;
    final skillsList = (json['skills'] as List<dynamic>?)
            ?.map((e) => ProfileSkillDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];

    return JobSeekerProfileDto(
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      displayName: json['displayName'] as String?,
      avatarUrl: json['avatarUrl'] as String?,
      address: json['address'] as String?,
      latitude: (locationMap?['latitude'] as num?)?.toDouble(),
      longitude: (locationMap?['longitude'] as num?)?.toDouble(),
      selfIntroduction: json['selfIntroduction'] as String?,
      profileVisibility: (json['profileVisibility'] ?? 'PUBLIC').toString(),
      skills: skillsList,
      hasEkycVerified: json['hasEkycVerified'] as bool? ?? false,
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
      skillId: json['skillId'] as int? ?? 0,
      name: (json['name'] ?? '').toString(),
      proficiencyLevel: json['proficiencyLevel'] as String?,
    );
  }
}
