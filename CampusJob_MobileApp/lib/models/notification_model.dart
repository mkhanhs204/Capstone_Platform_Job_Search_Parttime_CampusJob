import 'dart:convert';

class NotificationDto {
  final int id;
  final String title;
  final String content;
  final String? type; // OFFER | APPLICATION | SYSTEM | HIGH_MATCH_JOB_ALERT
  final String? targetUrl;
  final Map<String, dynamic>? payload;
  bool isRead;
  final String createdAtUtc;

  NotificationDto({
    required this.id,
    required this.title,
    required this.content,
    this.type,
    this.targetUrl,
    this.payload,
    this.isRead = false,
    required this.createdAtUtc,
  });

  bool get isHighMatchAlert =>
      (type ?? '').toUpperCase() == 'HIGH_MATCH_JOB_ALERT' ||
      title.toLowerCase().contains('việc làm phù hợp') ||
      title.toLowerCase().contains('việc làm mới phù hợp');

  String? get alertMode => payload?['alertMode']?.toString();

  int? get jobId {
    final raw = payload?['jobId'];
    if (raw is int) return raw;
    if (raw is num) return raw.toInt();
    return int.tryParse(raw?.toString() ?? '');
  }

  List<int> get jobIds {
    final raw = payload?['jobIds'];
    if (raw is List) {
      return raw
          .map((e) => e is num ? e.toInt() : int.tryParse(e.toString()) ?? 0)
          .where((id) => id > 0)
          .toList();
    }
    if (raw is String && raw.trim().isNotEmpty) {
      return raw
          .split(',')
          .map((s) => int.tryParse(s.trim()) ?? 0)
          .where((id) => id > 0)
          .toList();
    }
    return const [];
  }

  int? get minScore {
    final raw = payload?['minScore'];
    if (raw is int) return raw;
    if (raw is num) return raw.toInt();
    return int.tryParse(raw?.toString() ?? '');
  }

  factory NotificationDto.fromJson(Map<String, dynamic> json) {
    final parsedPayload = _parsePayload(json['payload']);
    final resolvedTargetUrl = json['targetUrl'] as String? ??
        parsedPayload?['targetUrl']?.toString() ??
        parsedPayload?['url']?.toString();

    return NotificationDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      content: (json['content'] ?? json['message'] ?? '').toString(),
      type: (json['type'] ?? json['notificationType'])?.toString(),
      targetUrl: resolvedTargetUrl,
      payload: parsedPayload,
      isRead: json['isRead'] as bool? ?? false,
      createdAtUtc:
          (json['createdAtUtc'] ?? json['timestamp'] ?? '').toString(),
    );
  }

  static Map<String, dynamic>? _parsePayload(dynamic raw) {
    if (raw == null) return null;
    if (raw is Map<String, dynamic>) return raw;
    if (raw is Map) {
      return raw.map((k, v) => MapEntry(k.toString(), v));
    }
    if (raw is String && raw.trim().isNotEmpty) {
      try {
        final decoded = jsonDecode(raw);
        if (decoded is Map<String, dynamic>) return decoded;
        if (decoded is Map) {
          return decoded.map((k, v) => MapEntry(k.toString(), v));
        }
      } catch (_) {}
    }
    return null;
  }
}
