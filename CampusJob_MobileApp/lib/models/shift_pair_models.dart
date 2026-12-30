/// Cặp ca: hai đơn ứng tuyển được ghép để nhắc giờ và cảnh báo khi một bên đổi.
library;

class OfferPairItemDto {
  final int pairId;

  /// FIRST_ENDED | SECOND_ENDED | FIRST_CONFIRMED | SECOND_CONFIRMED | BOTH_OFFERED |
  /// SECOND_OFFER_FIRST_PENDING | FIRST_OFFER_SECOND_PENDING | BOTH_PENDING
  final String situation;
  final int otherApplicationId;
  final String otherJobTitle;
  final String otherCompanyName;
  final String otherStatus;
  final String? otherDeadlineUtc;
  final String? leaveAtUtc;
  final bool reminderEnabled;
  final int restMinutes;
  final int? travelMin;
  final bool? travelFits;

  /// Đơn đang mở là ca 1 của cặp này.
  final bool isPrimary;

  const OfferPairItemDto({
    required this.pairId,
    required this.situation,
    required this.otherApplicationId,
    this.otherJobTitle = '',
    this.otherCompanyName = '',
    this.otherStatus = '',
    this.otherDeadlineUtc,
    this.leaveAtUtc,
    this.reminderEnabled = false,
    this.restMinutes = 0,
    this.travelMin,
    this.travelFits,
    this.isPrimary = false,
  });

  factory OfferPairItemDto.fromJson(Map<String, dynamic> json) =>
      OfferPairItemDto(
        pairId: (json['pairId'] as num?)?.toInt() ?? 0,
        situation: (json['situation'] ?? '').toString(),
        otherApplicationId:
            (json['otherApplicationId'] as num?)?.toInt() ?? 0,
        otherJobTitle: (json['otherJobTitle'] ?? '').toString(),
        otherCompanyName: (json['otherCompanyName'] ?? '').toString(),
        otherStatus: (json['otherStatus'] ?? '').toString(),
        otherDeadlineUtc: json['otherDeadlineUtc']?.toString(),
        leaveAtUtc: json['leaveAtUtc']?.toString(),
        reminderEnabled: json['reminderEnabled'] == true,
        restMinutes: (json['restMinutes'] as num?)?.toInt() ?? 0,
        travelMin: (json['travelMin'] as num?)?.toInt(),
        travelFits: json['travelFits'] as bool?,
        isPrimary: json['isPrimary'] == true,
      );
}

class OfferPairContextDto {
  final int applicationId;

  /// PRIMARY | SECONDARY | NONE
  final String role;
  final String? effectiveDeadlineUtc;
  final List<OfferPairItemDto> pairs;

  const OfferPairContextDto({
    required this.applicationId,
    this.role = 'NONE',
    this.effectiveDeadlineUtc,
    this.pairs = const [],
  });

  factory OfferPairContextDto.fromJson(Map<String, dynamic> json) =>
      OfferPairContextDto(
        applicationId: (json['applicationId'] as num?)?.toInt() ?? 0,
        role: (json['role'] ?? 'NONE').toString(),
        effectiveDeadlineUtc: json['effectiveDeadlineUtc']?.toString(),
        pairs: [
          if (json['pairs'] is List)
            for (final item in json['pairs'] as List)
              if (item is Map)
                OfferPairItemDto.fromJson(item.cast<String, dynamic>()),
        ],
      );
}
