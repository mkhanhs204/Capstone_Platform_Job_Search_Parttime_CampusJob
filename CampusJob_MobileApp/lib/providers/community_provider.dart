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

  bool _isLoading = false;
  bool _isLoadingComments = false;
  bool _isSubmitting = false;
  String? _errorMessage;

  List<CommunityPost> get posts => _posts;
  List<CommunityComment> get comments => _comments;
  CommunityPost? get selectedPost => _selectedPost;
  bool get isLoading => _isLoading;
  bool get isLoadingComments => _isLoadingComments;
  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;

  void clearState() {
    _posts = [];
    _comments = [];
    _selectedPost = null;
    _errorMessage = null;
    notifyListeners();
  }

  /// Lấy danh sách bài viết cộng đồng
  Future<void> fetchPosts({String? typeFilter, bool mineOnly = false}) async {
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

  /// Đăng bài viết mới (upload ảnh lên /upload-image trước nếu có, rồi POST JSON)
  Future<bool> createPost({
    String? title,
    required String content,
    String postType = 'EXPERIENCE',
    File? imageFile,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      String finalContent = content.trim();
      if (title != null && title.trim().isNotEmpty) {
        finalContent = '${title.trim()}\n\n$finalContent';
      }

      if (imageFile != null) {
        final fileName = imageFile.path.split(Platform.pathSeparator).last;
        final formData = FormData.fromMap({
          'File': await MultipartFile.fromFile(
            imageFile.path,
            filename: fileName,
          ),
        });
        final imgRes = await _dio.post(
          ApiEndpoints.uploadPostImage,
          data: formData,
        );
        final imgUrl = (imgRes.data is Map<String, dynamic>)
            ? (imgRes.data['imageUrl'] ?? imgRes.data['ImageUrl'])?.toString()
            : null;
        if (imgUrl != null && imgUrl.isNotEmpty) {
          finalContent = '$finalContent\n\n$imgUrl';
        }
      }

      final response = await _dio.post(
        ApiEndpoints.communityPosts,
        data: {
          'content': finalContent,
          'type': postType,
        },
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        _isSubmitting = false;
        notifyListeners();
        await fetchPosts();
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
