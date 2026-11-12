String _parseApplicationStatus(dynamic val) {
  if (val == null) return 'PENDING';
  if (val is int) {
    switch (val) {
      case 0:
        return 'PENDING';
      case 1:
        return 'OFFERED';
      case 2:
        return 'CONFIRMED';
      case 3:
        return 'DECLINED';
      case 4:
        return 'OFFER_EXPIRED';
      case 5:
        return 'CANCELLED_CONFLICT';
      case 6:
        return 'REJECTED';
      case 7:
        return 'WITHDRAWN';
      case 8:
        return 'COMPLETED';
      case 9:
        return 'NO_SHOW';
      default:
        return 'PENDING';
    }
  }
  return val.toString().toUpperCase();
}

class ApplicationSummaryDto {
  final int id;
  final int jobId;
  final int jobTimeSlotId;
  final String jobTitle;
  final String companyName;
  final String workDate;
  final String startTime;
  final String endTime;
  final num? salary;
  final String status;
  final String appliedAtUtc;
  final String? offerExpiresAtUtc;

  ApplicationSummaryDto({
    required this.id,
    required this.jobId,
    required this.jobTimeSlotId,
    required this.jobTitle,
    required this.companyName,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    this.salary,
    required this.status,
    required this.appliedAtUtc,
    this.offerExpiresAtUtc,
  });

  factory ApplicationSummaryDto.fromJson(Map<String, dynamic> json) {
    return ApplicationSummaryDto(
      id: json['id'] as int? ?? 0,
      jobId: json['jobId'] as int? ?? 0,
      jobTimeSlotId: json['jobTimeSlotId'] as int? ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      salary: json['salary'] as num?,
      status: _parseApplicationStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
    );
  }

  bool get isOffered => status.toUpperCase() == 'OFFERED';
  bool get isConfirmed => status.toUpperCase() == 'CONFIRMED';
  bool get isPending => status.toUpperCase() == 'PENDING';
  bool get isCompleted => status.toUpperCase() == 'COMPLETED';
}

class ApplicationDetailDto {
  final int id;
  final int jobId;
  final int jobTimeSlotId;
  final String jobTitle;
  final String jobDescription;
  final String address;
  final String companyName;
  final String? companyLogoUrl;
  final String workDate;
  final String startTime;
  final String endTime;
  final num? salaryPerHour;
  final String status;
  final String appliedAtUtc;
  final String? offerExpiresAtUtc;
  final String? rejectionReason;
  final bool hasCheckedIn;
  final String? checkedInAtUtc;

  ApplicationDetailDto({
    required this.id,
    required this.jobId,
    required this.jobTimeSlotId,
    required this.jobTitle,
    required this.jobDescription,
    required this.address,
    required this.companyName,
    this.companyLogoUrl,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    this.salaryPerHour,
    required this.status,
    required this.appliedAtUtc,
    this.offerExpiresAtUtc,
    this.rejectionReason,
    this.hasCheckedIn = false,
    this.checkedInAtUtc,
  });

  factory ApplicationDetailDto.fromJson(Map<String, dynamic> json) {
    return ApplicationDetailDto(
      id: json['id'] as int? ?? 0,
      jobId: json['jobId'] as int? ?? 0,
      jobTimeSlotId: json['jobTimeSlotId'] as int? ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobDescription: (json['jobDescription'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyLogoUrl: json['companyLogoUrl'] as String?,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      salaryPerHour: json['salaryPerHour'] as num?,
      status: _parseApplicationStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
      rejectionReason: json['rejectionReason'] as String?,
      hasCheckedIn: json['hasCheckedIn'] as bool? ?? false,
      checkedInAtUtc: json['checkedInAtUtc'] as String?,
    );
  }
}
