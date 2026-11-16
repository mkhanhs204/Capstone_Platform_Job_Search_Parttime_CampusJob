class NotificationDto {
  final int id;
  final String title;
  final String content;
  final String? type; // OFFER | APPLICATION | SYSTEM
  final String? targetUrl;
  bool isRead;
  final String createdAtUtc;

  NotificationDto({
    required this.id,
    required this.title,
    required this.content,
    this.type,
    this.targetUrl,
    this.isRead = false,
    required this.createdAtUtc,
  });

  factory NotificationDto.fromJson(Map<String, dynamic> json) {
    return NotificationDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      content: (json['content'] ?? '').toString(),
      type: (json['type'] ?? json['notificationType'])?.toString(),
      targetUrl: json['targetUrl'] as String?,
      isRead: json['isRead'] as bool? ?? false,
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
    );
  }
}
