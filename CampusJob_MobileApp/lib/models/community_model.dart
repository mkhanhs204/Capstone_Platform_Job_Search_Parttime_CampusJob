import '../core/utils/html_text_formatter.dart';

class CommunityComment {
  final int id;
  final int postId;
  final String authorId;
  final String authorName;
  final String? authorRole;
  final String? authorAvatarUrl;
  final String content;
  final String createdAtUtc;

  CommunityComment({
    required this.id,
    required this.postId,
    required this.authorId,
    required this.authorName,
    this.authorRole,
    this.authorAvatarUrl,
    required this.content,
    required this.createdAtUtc,
  });

  List<String> get displayImages => HtmlTextFormatter.extractImageUrls(content);

  String get displayContent => HtmlTextFormatter.toPlainText(
        content,
        stripImageUrls: displayImages,
      );

  factory CommunityComment.fromJson(Map<String, dynamic> json) {
    return CommunityComment(
      id: (json['id'] as num?)?.toInt() ?? 0,
      postId: (json['postId'] as num?)?.toInt() ?? 0,
      authorId: (json['authorId'] ?? json['userId'] ?? '').toString(),
      authorName: (json['authorName'] ?? json['userName'] ?? 'Thành viên').toString(),
      authorRole: (json['authorRole'] ?? json['userRole']) as String?,
      authorAvatarUrl: json['authorAvatarUrl'] as String?,
      content: (json['content'] ?? '').toString(),
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
    );
  }
}

class CommunityPost {
  final int id;
  final String authorId;
  final String authorName;
  final String? authorRole;
  final String? authorAvatarUrl;
  final String? title;
  final String? type;
  final String content;
  final String? imageUrl;
  int likesCount;
  int commentsCount;
  bool isLiked;
  final bool isHidden;
  final String? moderationStatus;
  final String createdAtUtc;

  CommunityPost({
    required this.id,
    required this.authorId,
    required this.authorName,
    this.authorRole,
    this.authorAvatarUrl,
    this.title,
    this.type,
    required this.content,
    this.imageUrl,
    this.likesCount = 0,
    this.commentsCount = 0,
    this.isLiked = false,
    this.isHidden = false,
    this.moderationStatus,
    required this.createdAtUtc,
  });

  CommunityPost copyWith({
    String? title,
    bool clearTitle = false,
    String? type,
    String? content,
    String? imageUrl,
    bool clearImageUrl = false,
    int? likesCount,
    int? commentsCount,
    bool? isLiked,
    String? createdAtUtc,
  }) {
    return CommunityPost(
      id: id,
      authorId: authorId,
      authorName: authorName,
      authorRole: authorRole,
      authorAvatarUrl: authorAvatarUrl,
      title: clearTitle ? null : (title ?? this.title),
      type: type ?? this.type,
      content: content ?? this.content,
      imageUrl: clearImageUrl ? null : (imageUrl ?? this.imageUrl),
      likesCount: likesCount ?? this.likesCount,
      commentsCount: commentsCount ?? this.commentsCount,
      isLiked: isLiked ?? this.isLiked,
      isHidden: isHidden,
      moderationStatus: moderationStatus,
      createdAtUtc: createdAtUtc ?? this.createdAtUtc,
    );
  }

  List<String> get displayImages {
    final seen = <String>{};
    final result = <String>[];
    if (imageUrl != null && imageUrl!.trim().isNotEmpty) {
      final direct = imageUrl!.trim();
      if (seen.add(direct)) result.add(direct);
    }
    for (final embedded in HtmlTextFormatter.extractImageUrls(content)) {
      if (seen.add(embedded)) result.add(embedded);
    }
    return result;
  }

  String get displayContent => HtmlTextFormatter.toPlainText(
        content,
        stripImageUrls: displayImages,
      );

  String? get displayTitle {
    if (title == null) return null;
    final cleaned = HtmlTextFormatter.toPlainText(title);
    return cleaned.isEmpty ? null : cleaned;
  }

  static String? _normalizePostType(dynamic rawType) {
    if (rawType == null) return null;
    final s = rawType.toString().trim().toUpperCase();
    switch (s) {
      case '0':
      case 'EXPERIENCE':
        return 'EXPERIENCE';
      case '1':
      case 'TIP':
        return 'TIP';
      case '2':
      case 'WARNING':
        return 'WARNING';
      default:
        return s.isEmpty ? null : s;
    }
  }

  factory CommunityPost.fromJson(Map<String, dynamic> json) {
    return CommunityPost(
      id: (json['id'] as num?)?.toInt() ?? 0,
      authorId: (json['authorId'] ?? '').toString(),
      authorName: (json['authorName'] ?? 'Ẩn danh').toString(),
      authorRole: json['authorRole'] as String?,
      authorAvatarUrl: json['authorAvatarUrl'] as String?,
      title: json['title'] as String?,
      type: _normalizePostType(json['type']),
      content: (json['content'] ?? '').toString(),
      imageUrl: json['imageUrl'] as String?,
      likesCount: (json['likesCount'] ?? json['likeCount'] as num?)?.toInt() ?? 0,
      commentsCount:
          (json['commentsCount'] ?? json['commentCount'] as num?)?.toInt() ?? 0,
      isLiked: json['isLiked'] as bool? ?? false,
      isHidden: json['isHidden'] as bool? ?? false,
      moderationStatus: json['moderationStatus']?.toString().toUpperCase(),
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
    );
  }
}
