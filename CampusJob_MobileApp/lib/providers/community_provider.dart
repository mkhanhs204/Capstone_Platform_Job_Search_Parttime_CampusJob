import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/community_model.dart';

class CommunityProvider extends ChangeNotifier {
  CommunityProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _dio => _dioOverride ?? ApiClient().dio;

  List<CommunityPost> _posts = [];
  List<CommunityComment> _comments = [];
  CommunityPost? _selectedPost;
  CommunityPost? _lastUpdatedPost;

  bool _isLoading = false;
  bool _isLoadingComments = false;
  bool _isSubmitting = false;
  String? _errorMessage;
  String? _lastCreateMessage;
  String? _lastModerationStatus;
  String? _lastTypeFilter;
  bool _lastMineOnly = false;

  List<CommunityPost> get posts => _posts;
  List<CommunityComment> get comments => _comments;
  CommunityPost? get selectedPost => _selectedPost;
  CommunityPost? get lastUpdatedPost => _lastUpdatedPost;
  bool get isLoading => _isLoading;
  bool get isLoadingComments => _isLoadingComments;
  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;
  String? get lastCreateMessage => _lastCreateMessage;
  String? get lastModerationStatus => _lastModerationStatus;

  void clearState() {
    _posts = [];
    _comments = [];
    _selectedPost = null;
    _lastUpdatedPost = null;
    _errorMessage = null;
    _lastCreateMessage = null;
    _lastModerationStatus = null;
    _lastTypeFilter = null;
    _lastMineOnly = false;
    notifyListeners();
  }

  /// Lấy danh sách bài viết cộng đồng
  Future<void> fetchPosts({String? typeFilter, bool mineOnly = false}) async {
    _lastTypeFilter = typeFilter;
    _lastMineOnly = mineOnly;
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final Map<String, dynamic> params = {'limit': 30};
      if (typeFilter != null && typeFilter.isNotEmpty && typeFilter != 'ALL') {
        params['type'] = typeFilter;
      }

      final response = await _dio.get(
        mineOnly ? ApiEndpoints.myPosts : ApiEndpoints.communityPosts,
        queryParameters: params,
      );

      if (response.statusCode == 200 && response.data != null) {
        final items =
            (response.data['items'] ?? response.data) as List<dynamic>;
        _posts = items
            .map((e) => CommunityPost.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _posts = [];
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Lấy bình luận của một bài viết
  Future<void> fetchComments(int postId) async {
    _isLoadingComments = true;
    _comments = [];
    notifyListeners();

    try {
      final response = await _dio.get(
        ApiEndpoints.postComments(postId),
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ??
            response.data['value']?['items'] ??
            response.data) as List<dynamic>;
        _comments = items
            .map((e) => CommunityComment.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (_) {
      _comments = [];
    } finally {
      _isLoadingComments = false;
      notifyListeners();
    }
  }

  static int _postTypeToInt(String postType) {
    switch (postType.trim().toUpperCase()) {
      case '0':
      case 'EXPERIENCE':
        return 0;
      case '1':
      case 'TIP':
        return 1;
      case '2':
      case 'WARNING':
        return 2;
      default:
        return 1;
    }
  }

  static DioMediaType? _imageMediaTypeFor(String fileName) {
    final ext = fileName.contains('.')
        ? fileName.split('.').last.trim().toLowerCase()
        : '';
    switch (ext) {
      case 'jpg':
      case 'jpeg':
        return DioMediaType('image', 'jpeg');
      case 'png':
        return DioMediaType('image', 'png');
      case 'webp':
        return DioMediaType('image', 'webp');
      case 'gif':
        return DioMediaType('image', 'gif');
      default:
        return null;
    }
  }

  static String _escapeHtml(String text) {
    return text
        .replaceAll('&', '&amp;')
        .replaceAll('<', '&lt;')
        .replaceAll('>', '&gt;')
        .replaceAll('"', '&quot;')
        .replaceAll("'", '&#39;');
  }

  static String _normalizePostType(String postType) {
    switch (postType.trim().toUpperCase()) {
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
        return 'TIP';
    }
  }

  Future<List<String>?> _uploadImageFiles(List<File> files) async {
    final uploadedUrls = <String>[];
    for (final file in files) {
      final fileName = file.path.split(Platform.pathSeparator).last;
      final mediaType = _imageMediaTypeFor(fileName);
      if (mediaType == null) {
        _errorMessage = 'Chỉ hỗ trợ định dạng ảnh JPEG, PNG, WEBP và GIF.';
        return null;
      }
      final fileSize = await file.length();
      if (fileSize > 5 * 1024 * 1024) {
        _errorMessage = 'Dung lượng mỗi ảnh tối đa là 5 MB.';
        return null;
      }

      final formData = FormData.fromMap({
        'File': await MultipartFile.fromFile(
          file.path,
          filename: fileName,
          contentType: mediaType,
        ),
      });
      final imgRes = await _dio.post(
        ApiEndpoints.uploadPostImage,
        data: formData,
        options: Options(
          sendTimeout: const Duration(seconds: 45),
          receiveTimeout: const Duration(seconds: 45),
        ),
      );
      final imgUrl = (imgRes.data is Map<String, dynamic>)
          ? (imgRes.data['imageUrl'] ?? imgRes.data['ImageUrl'])?.toString()
          : null;
      if (imgUrl != null && imgUrl.isNotEmpty) {
        uploadedUrls.add(imgUrl);
      }
    }
    return uploadedUrls;
  }

  static String _buildPostContent(
    String trimmedContent,
    List<String> imageUrls,
  ) {
    if (imageUrls.isEmpty) return trimmedContent;
    final paragraphs = trimmedContent
        .split('\n')
        .map((line) => _escapeHtml(line))
        .join('<br>');
    final imgTags = imageUrls
        .map((url) =>
            '<p><img src="${_escapeHtml(url)}" alt="Ảnh đính kèm" /></p>')
        .join();
    return '<p>$paragraphs</p>$imgTags';
  }

  /// Đăng bài viết mới (upload ảnh lên /upload-image trước nếu có, rồi POST JSON chuẩn BE & Web)
  Future<bool> createPost({
    String? title,
    required String content,
    String postType = 'TIP',
    File? imageFile,
    List<File> imageFiles = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    _lastCreateMessage = null;
    _lastModerationStatus = null;
    notifyListeners();

    try {
      String trimmedContent = content.trim();
      if (title != null && title.trim().isNotEmpty) {
        trimmedContent = '${title.trim()}\n\n$trimmedContent';
      }

      final allImages = <File>[
        ?imageFile,
        ...imageFiles,
      ];

      final uploadedUrls = await _uploadImageFiles(allImages);
      if (uploadedUrls == null) {
        _isSubmitting = false;
        notifyListeners();
        return false;
      }

      final finalContent = _buildPostContent(trimmedContent, uploadedUrls);

      final response = await _dio.post(
        ApiEndpoints.communityPosts,
        data: {
          'content': finalContent,
          'type': _postTypeToInt(postType),
        },
        options: Options(
          sendTimeout: const Duration(seconds: 30),
          receiveTimeout: const Duration(seconds: 60),
        ),
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        if (response.data is Map<String, dynamic>) {
          final data = response.data as Map<String, dynamic>;
          _lastModerationStatus =
              (data['moderationStatus'] ?? data['ModerationStatus'])
                  ?.toString()
                  .toUpperCase();
          _lastCreateMessage =
              (data['message'] ?? data['Message'])?.toString().trim();
        }
        _isSubmitting = false;
        notifyListeners();
        await fetchPosts(
          typeFilter: _lastTypeFilter,
          mineOnly: _lastMineOnly,
        );
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Chỉnh sửa bài viết cộng đồng của chính mình (PUT /api/community/posts/{id})
  Future<bool> updatePost({
    required int postId,
    required String content,
    required String postType,
    List<String> existingImageUrls = const [],
    List<File> newImageFiles = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    _lastUpdatedPost = null;
    notifyListeners();

    try {
      final trimmedContent = content.trim();
      final uploadedUrls = await _uploadImageFiles(newImageFiles);
      if (uploadedUrls == null) {
        _isSubmitting = false;
        notifyListeners();
        return false;
      }

      final seen = <String>{};
      final combinedUrls = <String>[];
      for (final rawUrl in [...existingImageUrls, ...uploadedUrls]) {
        final cleaned = rawUrl.trim();
        if (cleaned.isNotEmpty && seen.add(cleaned)) {
          combinedUrls.add(cleaned);
        }
      }

      final finalContent = _buildPostContent(trimmedContent, combinedUrls);
      final normalizedType = _normalizePostType(postType);

      final response = await _dio.put(
        ApiEndpoints.postDetail(postId),
        data: {
          'content': finalContent,
          'type': _postTypeToInt(normalizedType),
        },
        options: Options(
          sendTimeout: const Duration(seconds: 30),
          receiveTimeout: const Duration(seconds: 60),
        ),
      );

      if (response.statusCode == 200 || response.statusCode == 204) {
        final idx = _posts.indexWhere((p) => p.id == postId);
        if (idx >= 0) {
          final updated = _posts[idx].copyWith(
            clearTitle: true,
            clearImageUrl: true,
            content: finalContent,
            type: normalizedType,
          );
          _posts[idx] = updated;
          _lastUpdatedPost = updated;
        }
        if (_selectedPost?.id == postId) {
          _selectedPost = _selectedPost!.copyWith(
            clearTitle: true,
            clearImageUrl: true,
            content: finalContent,
            type: normalizedType,
          );
          _lastUpdatedPost ??= _selectedPost;
        }
        _isSubmitting = false;
        notifyListeners();
        await fetchPosts(
          typeFilter: _lastTypeFilter,
          mineOnly: _lastMineOnly,
        );
        final refreshedIdx = _posts.indexWhere((p) => p.id == postId);
        if (refreshedIdx >= 0) {
          _lastUpdatedPost = _posts[refreshedIdx];
          if (_selectedPost?.id == postId) {
            _selectedPost = _posts[refreshedIdx];
          }
          notifyListeners();
        }
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Xóa bài viết cộng đồng của chính mình (DELETE /api/community/posts/{id})
  Future<bool> deletePost(int postId) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.delete(ApiEndpoints.postDetail(postId));

      if (response.statusCode == 200 || response.statusCode == 204) {
        _posts.removeWhere((p) => p.id == postId);
        if (_selectedPost?.id == postId) {
          _selectedPost = null;
        }
        if (_lastUpdatedPost?.id == postId) {
          _lastUpdatedPost = null;
        }
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Thích hoặc Bỏ thích bài viết (PUT /like, DELETE /unlike theo CommunityPostsController)
  Future<void> toggleLikePost(CommunityPost post) async {
    final previousState = post.isLiked;
    final previousCount = post.likesCount;

    post.isLiked = !post.isLiked;
    post.likesCount = (post.likesCount + (post.isLiked ? 1 : -1)).clamp(0, 999999);
    notifyListeners();

    try {
      if (post.isLiked) {
        await _dio.put(ApiEndpoints.postLike(post.id));
      } else {
        await _dio.delete(ApiEndpoints.postUnlike(post.id));
      }
    } catch (_) {
      post.isLiked = previousState;
      post.likesCount = previousCount;
      notifyListeners();
    }
  }

  /// Thêm bình luận
  Future<bool> addComment({
    required int postId,
    required String content,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.postComments(postId),
        data: {'content': content.trim()},
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        final idx = _posts.indexWhere((p) => p.id == postId);
        if (idx >= 0) {
          _posts[idx].commentsCount += 1;
        }
        await fetchComments(postId);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Chỉnh sửa bình luận của chính mình
  Future<bool> updateComment({
    required int postId,
    required int commentId,
    required String content,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.put(
        ApiEndpoints.postCommentDetail(postId, commentId),
        data: {'content': content.trim()},
      );

      if (response.statusCode == 200 || response.statusCode == 204) {
        await fetchComments(postId);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Xóa bình luận của chính mình
  Future<bool> deleteComment({
    required int postId,
    required int commentId,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.delete(
        ApiEndpoints.postCommentDetail(postId, commentId),
      );

      if (response.statusCode == 200 || response.statusCode == 204) {
        final idx = _posts.indexWhere((p) => p.id == postId);
        if (idx >= 0 && _posts[idx].commentsCount > 0) {
          _posts[idx].commentsCount -= 1;
        }
        await fetchComments(postId);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }
}
