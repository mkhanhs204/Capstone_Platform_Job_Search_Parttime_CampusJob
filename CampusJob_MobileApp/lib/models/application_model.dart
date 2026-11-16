import 'job_model.dart';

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
  final String? salaryType;
  final String status;
  final String appliedAtUtc;
  final String? offerExpiresAtUtc;
  final String? companyLogoUrl;
  final String? address;
  final int? jobType;
  final String? recurringShiftName;
  final String? deadline;
  final bool isRemote;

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
    this.salaryType,
    required this.status,
    required this.appliedAtUtc,
    this.offerExpiresAtUtc,
    this.companyLogoUrl,
    this.address,
    this.jobType,
    this.recurringShiftName,
    this.deadline,
    this.isRemote = false,
  });

  factory ApplicationSummaryDto.fromJson(Map<String, dynamic> json) {
    return ApplicationSummaryDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTimeSlotId: (json['jobTimeSlotId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      salary: json['salary'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      status: _parseApplicationStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
      companyLogoUrl: json['companyLogoUrl'] as String?,
      address: json['address'] as String?,
      jobType: json['jobType'] == null ? null : parseJobTypeInt(json['jobType']),
      recurringShiftName: json['recurringShiftName'] as String?,
      deadline: json['deadline'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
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
  final String? salaryType;
  final String? coverNote;
  final String status;
  final String appliedAtUtc;
  final String? offerExpiresAtUtc;
  final String? rejectionReason;
  final bool hasCheckedIn;
  final String? checkedInAtUtc;
  final bool hasCvSnapshot;
  final String? aiScreeningStatus;
  final String? recurringShiftName;
  final String? deadline;
  final bool isRemote;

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
    this.salaryType,
    this.coverNote,
    required this.status,
    required this.appliedAtUtc,
    this.offerExpiresAtUtc,
    this.rejectionReason,
    this.hasCheckedIn = false,
    this.checkedInAtUtc,
    this.hasCvSnapshot = false,
    this.aiScreeningStatus,
    this.recurringShiftName,
    this.deadline,
    this.isRemote = false,
  });

  factory ApplicationDetailDto.fromJson(Map<String, dynamic> json) {
    return ApplicationDetailDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTimeSlotId: (json['jobTimeSlotId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobDescription: (json['jobDescription'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyLogoUrl: json['companyLogoUrl'] as String?,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      salaryPerHour: (json['salaryPerHour'] ?? json['salary']) as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      coverNote: json['coverNote'] as String?,
      status: _parseApplicationStatus(json['status']),
      appliedAtUtc: (json['appliedAtUtc'] ?? '').toString(),
      offerExpiresAtUtc: json['offerExpiresAtUtc'] as String?,
      rejectionReason: json['rejectionReason'] as String?,
      hasCheckedIn: json['hasCheckedIn'] as bool? ?? false,
      checkedInAtUtc: json['checkedInAtUtc'] as String?,
      hasCvSnapshot: json['hasCvSnapshot'] as bool? ?? false,
      aiScreeningStatus: json['aiScreeningStatus']?.toString(),
      recurringShiftName: json['recurringShiftName'] as String?,
      deadline: json['deadline'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
    );
  }
}
