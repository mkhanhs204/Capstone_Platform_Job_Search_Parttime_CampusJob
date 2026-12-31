import '../core/utils/date_formatter.dart';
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

class RecruiterApplicationContact {
  final String? phoneNumber;
  final String? email;

  const RecruiterApplicationContact({this.phoneNumber, this.email});

  static RecruiterApplicationContact? fromApplicationJson(Map<String, dynamic> json) {
    final status = _parseApplicationStatus(json['status']);
    final contact = json['recruiterContact'];
    if (contact is! Map ||
        !const ['CONFIRMED', 'COMPLETED', 'NO_SHOW', 'NOSHOW'].contains(status)) {
      return null;
    }
    final phone = (contact['phoneNumber'] as String?)?.trim();
    final email = (contact['email'] as String?)?.trim();
    if ((phone?.isEmpty ?? true) && (email?.isEmpty ?? true)) return null;
    return RecruiterApplicationContact(phoneNumber: phone, email: email);
  }
}

class ApplicationSummaryDto {
  final int id;
  final int jobId;
  final int jobTimeSlotId;
  final int? jobRecurringShiftId;
  final String jobTitle;
  final String companyName;
  final RecruiterApplicationContact? recruiterContact;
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
  final String? recurringDaysOfWeek;
  final String? recurringStartDate;
  final String? recurringEndDate;
  final String? deadline;
  final bool isRemote;

  ApplicationSummaryDto({
    required this.id,
    required this.jobId,
    required this.jobTimeSlotId,
    this.jobRecurringShiftId,
    required this.jobTitle,
    required this.companyName,
    this.recruiterContact,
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
    this.recurringDaysOfWeek,
    this.recurringStartDate,
    this.recurringEndDate,
    this.deadline,
    this.isRemote = false,
  });

  factory ApplicationSummaryDto.fromJson(Map<String, dynamic> json) {
    return ApplicationSummaryDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTimeSlotId: (json['jobTimeSlotId'] as num?)?.toInt() ?? 0,
      jobRecurringShiftId: (json['jobRecurringShiftId'] as num?)?.toInt(),
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      recruiterContact: RecruiterApplicationContact.fromApplicationJson(json),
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
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      recurringStartDate: json['recurringStartDate']?.toString(),
      recurringEndDate: json['recurringEndDate']?.toString(),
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
  final int? jobRecurringShiftId;
  final int? jobType;
  final String jobTitle;
  final String jobDescription;
  final String address;
  final String companyName;
  final RecruiterApplicationContact? recruiterContact;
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
  final bool hasCvSnapshot;
  final String? aiScreeningStatus;
  final String? recurringShiftName;
  final String? recurringDaysOfWeek;
  final String? recurringStartDate;
  final String? recurringEndDate;
  final String? deadline;
  final bool isRemote;

  ApplicationDetailDto({
    required this.id,
    required this.jobId,
    required this.jobTimeSlotId,
    this.jobRecurringShiftId,
    this.jobType,
    required this.jobTitle,
    required this.jobDescription,
    required this.address,
    required this.companyName,
    this.recruiterContact,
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
    this.hasCvSnapshot = false,
    this.aiScreeningStatus,
    this.recurringShiftName,
    this.recurringDaysOfWeek,
    this.recurringStartDate,
    this.recurringEndDate,
    this.deadline,
    this.isRemote = false,
  });

  factory ApplicationDetailDto.fromJson(Map<String, dynamic> json) {
    return ApplicationDetailDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTimeSlotId: (json['jobTimeSlotId'] as num?)?.toInt() ?? 0,
      jobRecurringShiftId: (json['jobRecurringShiftId'] as num?)?.toInt(),
      jobType: json['jobType'] == null ? null : parseJobTypeInt(json['jobType']),
      jobTitle: (json['jobTitle'] ?? '').toString(),
      jobDescription: (json['jobDescription'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      recruiterContact: RecruiterApplicationContact.fromApplicationJson(json),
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
      hasCvSnapshot: json['hasCvSnapshot'] as bool? ?? false,
      aiScreeningStatus: json['aiScreeningStatus']?.toString(),
      recurringShiftName: json['recurringShiftName'] as String?,
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      recurringStartDate: json['recurringStartDate']?.toString(),
      recurringEndDate: json['recurringEndDate']?.toString(),
      deadline: json['deadline'] as String?,
      isRemote: json['isRemote'] as bool? ?? false,
    );
  }
}

// Both endpoints report action permissions at serverTimeUtc. Only narrow
// those permissions locally while a screen or consent dialog stays open.
mixin OfferTiming {
  String? get effectiveDeadlineUtc;
  String? get recruitmentExpiresAtUtc;
  String? get confirmBlockedReason;
  String? get serverTimeUtc;
  String get status;
  bool get isExpired;
  bool get hasValidOfferTerms;
  bool get canConfirm;
  bool get canDecline;

  final _received = DateTime.now().toUtc();
  DateTime get serverNow => (DateFormatter.tryParseUtc(serverTimeUtc) ?? _received)
      .add(DateTime.now().toUtc().difference(_received));
  DateTime? get responseEnd => DateFormatter.tryParseUtc(effectiveDeadlineUtc);
  bool get pastResponse => isExpired || responseEnd?.isAfter(serverNow) == false;
  bool get _active => status == 'OFFERED' && hasValidOfferTerms && !pastResponse;
  // The API caps project deadlines. Active shift offers survive recruitment expiry.
  bool get canAcceptNow => _active && canConfirm && confirmBlockedReason == null;
  bool get canDeclineNow => _active && canDecline;

  Iterable<Duration> get upcomingBoundaries sync* {
    if (!_active) return;
    final now = serverNow;
    final end = responseEnd;
    if (end != null && end.isAfter(now)) yield end.difference(now);
  }
}

class OfferInboxItemDto with OfferTiming {
  final int applicationId;
  final int jobId;
  final int? jobTimeSlotId;
  final int? jobRecurringShiftId;
  final int jobType;
  final String jobTitle;
  final String companyName;
  final String? companyLogoUrl;
  final String? address;
  final String workDate;
  final String startTime;
  final String endTime;
  final num? salary;
  final String? salaryType;
  @override
  final String status;
  final String? offeredAtUtc;
  final String? offerExpiresAtUtc;
  @override
  final String? effectiveDeadlineUtc;
  @override
  final String? serverTimeUtc;
  @override
  final String? recruitmentExpiresAtUtc;
  @override
  final String? confirmBlockedReason;
  @override
  final bool hasValidOfferTerms;
  @override
  final bool isExpired;
  final bool hasConfirmedShiftConflict;
  @override
  final bool canConfirm;
  @override
  final bool canDecline;
  final String? recurringShiftName;
  final String? recurringDaysOfWeek;
  final String? recurringStartDate;
  final String? recurringEndDate;
  final String? deadline;
  final bool isRemote;

  OfferInboxItemDto({
    required this.applicationId,
    required this.jobId,
    this.jobTimeSlotId,
    this.jobRecurringShiftId,
    this.jobType = 1,
    required this.jobTitle,
    required this.companyName,
    this.companyLogoUrl,
    this.address,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    this.salary,
    this.salaryType,
    required this.status,
    this.offeredAtUtc,
    this.offerExpiresAtUtc,
    this.effectiveDeadlineUtc,
    this.serverTimeUtc,
    this.recruitmentExpiresAtUtc,
    this.confirmBlockedReason,
    this.hasValidOfferTerms = true,
    this.isExpired = false,
    this.hasConfirmedShiftConflict = false,
    this.canConfirm = false,
    this.canDecline = false,
    this.recurringShiftName,
    this.recurringDaysOfWeek,
    this.recurringStartDate,
    this.recurringEndDate,
    this.deadline,
    this.isRemote = false,
  });

  factory OfferInboxItemDto.fromJson(Map<String, dynamic> json) {
    return OfferInboxItemDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTimeSlotId: (json['jobTimeSlotId'] as num?)?.toInt(),
      jobRecurringShiftId: (json['jobRecurringShiftId'] as num?)?.toInt(),
      jobType: parseJobTypeInt(json['jobType']),
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      companyLogoUrl: json['companyLogoUrl'] as String?,
      address: json['address'] as String?,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      salary: json['salary'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      status: _parseApplicationStatus(json['status']),
      offeredAtUtc: json['offeredAtUtc']?.toString(),
      offerExpiresAtUtc: json['offerExpiresAtUtc']?.toString(),
      effectiveDeadlineUtc: json['effectiveDeadlineUtc']?.toString(),
      serverTimeUtc: json['serverTimeUtc']?.toString(),
      recruitmentExpiresAtUtc: json['recruitmentExpiresAtUtc']?.toString(),
      confirmBlockedReason: json['confirmBlockedReason']?.toString(),
      hasValidOfferTerms: json['hasValidOfferTerms'] as bool? ?? true,
      isExpired: json['isExpired'] as bool? ?? false,
      hasConfirmedShiftConflict:
          json['hasConfirmedShiftConflict'] as bool? ?? false,
      canConfirm: json['canConfirm'] as bool? ?? false,
      canDecline: json['canDecline'] as bool? ?? false,
      recurringShiftName: json['recurringShiftName'] as String?,
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      recurringStartDate: json['recurringStartDate']?.toString(),
      recurringEndDate: json['recurringEndDate']?.toString(),
      deadline: json['deadline']?.toString(),
      isRemote: json['isRemote'] as bool? ?? false,
    );
  }
}

class OfferConflictItemDto {
  final int applicationId;
  final int jobId;
  final String jobTitle;
  final String companyName;
  final String workDate;
  final String startTime;
  final String endTime;
  final String status;
  final String? resultingStatus;
  final String? recurringDaysOfWeek;
  final String? recurringStartDate;
  final String? recurringEndDate;

  OfferConflictItemDto({
    required this.applicationId,
    required this.jobId,
    required this.jobTitle,
    required this.companyName,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    required this.status,
    this.resultingStatus,
    this.recurringDaysOfWeek,
    this.recurringStartDate,
    this.recurringEndDate,
  });

  factory OfferConflictItemDto.fromJson(Map<String, dynamic> json) {
    return OfferConflictItemDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      status: _parseApplicationStatus(json['status']),
      recurringDaysOfWeek: json['recurringDaysOfWeek']?.toString(),
      recurringStartDate: json['recurringStartDate']?.toString(),
      recurringEndDate: json['recurringEndDate']?.toString(),
      resultingStatus: json['resultingStatus'] != null
          ? _parseApplicationStatus(json['resultingStatus'])
          : null,
    );
  }
}

class OfferDetailDto with OfferTiming {
  final int applicationId;
  final int jobId;
  final int jobType;
  final String jobTitle;
  final String companyName;
  final String address;
  final String workDate;
  final String startTime;
  final String endTime;
  @override
  final String status;
  @override
  final String? effectiveDeadlineUtc;
  @override
  final String? serverTimeUtc;
  @override
  final String? recruitmentExpiresAtUtc;
  @override
  final String? confirmBlockedReason;
  @override
  final bool hasValidOfferTerms;
  @override
  final bool isExpired;
  @override
  final bool canConfirm;
  @override
  final bool canDecline;
  final String impactVersion;
  final List<OfferConflictItemDto> affectedApplications;
  final List<OfferConflictItemDto> blockingConfirmedApplications;
  final String? recurringShiftName;
  final String? recurringDaysOfWeek;
  final String? deadline;
  final bool isRemote;
  final int? jobRecurringShiftId;
  final String? recurringEndDate;

  OfferDetailDto({
    required this.applicationId,
    required this.jobId,
    this.jobType = 1,
    required this.jobTitle,
    required this.companyName,
    required this.address,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    required this.status,
    this.effectiveDeadlineUtc,
    this.serverTimeUtc,
    this.recruitmentExpiresAtUtc,
    this.confirmBlockedReason,
    this.hasValidOfferTerms = true,
    this.isExpired = false,
    this.canConfirm = false,
    this.canDecline = false,
    this.impactVersion = '',
    this.affectedApplications = const [],
    this.blockingConfirmedApplications = const [],
    this.recurringShiftName,
    this.recurringDaysOfWeek,
    this.deadline,
    this.isRemote = false,
    this.jobRecurringShiftId,
    this.recurringEndDate,
  });

  factory OfferDetailDto.fromJson(Map<String, dynamic> json) {
    final impact = json['impact'] as Map<String, dynamic>? ?? {};
    final affected = (impact['affectedApplications'] as List<dynamic>? ?? [])
        .map((e) => OfferConflictItemDto.fromJson(e as Map<String, dynamic>))
        .toList();
    final blocking =
        (impact['blockingConfirmedApplications'] as List<dynamic>? ?? [])
            .map(
              (e) => OfferConflictItemDto.fromJson(e as Map<String, dynamic>),
            )
            .toList();

    return OfferDetailDto(
      applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      jobType: parseJobTypeInt(json['jobType']),
      jobTitle: (json['jobTitle'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      status: _parseApplicationStatus(json['status']),
      effectiveDeadlineUtc: json['effectiveDeadlineUtc']?.toString(),
      serverTimeUtc: json['serverTimeUtc']?.toString(),
      recruitmentExpiresAtUtc: json['recruitmentExpiresAtUtc']?.toString(),
      confirmBlockedReason: json['confirmBlockedReason']?.toString(),
      hasValidOfferTerms: json['hasValidOfferTerms'] as bool? ?? true,
      isExpired: json['isExpired'] as bool? ?? false,
      canConfirm: json['canConfirm'] as bool? ?? false,
      canDecline: json['canDecline'] as bool? ?? false,
      impactVersion: (impact['impactVersion'] ?? '').toString(),
      affectedApplications: affected,
      blockingConfirmedApplications: blocking,
      recurringShiftName: json['recurringShiftName'] as String?,
      recurringDaysOfWeek: json['recurringDaysOfWeek'] as String?,
      deadline: json['deadline']?.toString(),
      isRemote: json['isRemote'] as bool? ?? false,
      jobRecurringShiftId: (json['jobRecurringShiftId'] as num?)?.toInt(),
      recurringEndDate: json['recurringEndDate']?.toString(),
    );
  }
}
