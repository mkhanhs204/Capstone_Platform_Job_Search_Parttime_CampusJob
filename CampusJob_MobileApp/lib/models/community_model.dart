class CommunityComment {
  final int id;
  final int postId;
  final String authorId;
  final String authorName;
  final String? authorAvatarUrl;
  final String content;
  final String createdAtUtc;

  CommunityComment({
    required this.id,
    required this.postId,
    required this.authorId,
    required this.authorName,
    this.authorAvatarUrl,
    required this.content,
    required this.createdAtUtc,
  });

  factory CommunityComment.fromJson(Map<String, dynamic> json) {
    return CommunityComment(
      id: json['id'] as int? ?? 0,
      postId: json['postId'] as int? ?? 0,
      authorId: (json['authorId'] ?? '').toString(),
      authorName: (json['authorName'] ?? 'Sinh viên').toString(),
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
  final String? authorAvatarUrl;
  final String? title;
  final String content;
  final String? imageUrl;
  int likesCount;
  int commentsCount;
  bool isLiked;
  final String createdAtUtc;

  CommunityPost({
    required this.id,
    required this.authorId,
    required this.authorName,
    this.authorAvatarUrl,
    this.title,
    required this.content,
    this.imageUrl,
    this.likesCount = 0,
    this.commentsCount = 0,
    this.isLiked = false,
    required this.createdAtUtc,
  });

  factory CommunityPost.fromJson(Map<String, dynamic> json) {
    return CommunityPost(
      id: json['id'] as int? ?? 0,
      authorId: (json['authorId'] ?? '').toString(),
      authorName: (json['authorName'] ?? 'Ẩn danh').toString(),
      authorAvatarUrl: json['authorAvatarUrl'] as String?,
      title: json['title'] as String?,
      content: (json['content'] ?? '').toString(),
      imageUrl: json['imageUrl'] as String?,
      likesCount: json['likesCount'] as int? ?? 0,
      commentsCount: json['commentsCount'] as int? ?? 0,
      isLiked: json['isLiked'] as bool? ?? false,
      createdAtUtc: (json['createdAtUtc'] ?? '').toString(),
    );
  }
}
