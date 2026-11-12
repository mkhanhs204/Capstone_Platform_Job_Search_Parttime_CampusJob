import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/community_model.dart';

class CommunityProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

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

  // Lấy danh sách bài viết diễn đàn sinh viên
  Future<void> fetchPosts() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
        ApiEndpoints.communityPosts,
        queryParameters: {'limit': 30},
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data) as List<dynamic>;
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

  // Lấy bình luận của một bài viết
  Future<void> fetchComments(int postId) async {
    _isLoadingComments = true;
    _comments = [];
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
        ApiEndpoints.postComments(postId),
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data['value']?['items'] ?? response.data)
            as List<dynamic>;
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

  // Đăng bài viết mới (hỗ trợ ảnh đính kèm từ Camera)
  Future<bool> createPost({
    String? title,
    required String content,
    File? imageFile,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      dynamic payload;
      if (imageFile != null) {
        final fileName = imageFile.path.split(Platform.pathSeparator).last;
        payload = FormData.fromMap({
          'title': title,
          'content': content.trim(),
          'image': await MultipartFile.fromFile(
            imageFile.path,
            filename: fileName,
          ),
        });
      } else {
        payload = {
          'title': title,
          'content': content.trim(),
        };
      }

      final response = await _apiClient.dio.post(
        ApiEndpoints.communityPosts,
        data: payload,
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

  // Thích hoặc Bỏ thích bài viết
  Future<void> toggleLikePost(CommunityPost post) async {
    final previousState = post.isLiked;
    final previousCount = post.likesCount;

    // Optimistic UI update
    post.isLiked = !post.isLiked;
    post.likesCount += post.isLiked ? 1 : -1;
    notifyListeners();

    try {
      if (post.isLiked) {
        await _apiClient.dio.post(ApiEndpoints.postLike(post.id));
      } else {
        await _apiClient.dio.post(ApiEndpoints.postUnlike(post.id));
      }
    } catch (_) {
      // Rollback
      post.isLiked = previousState;
      post.likesCount = previousCount;
      notifyListeners();
    }
  }

  // Thêm bình luận
  Future<bool> addComment({
    required int postId,
    required String content,
  }) async {
    _isSubmitting = true;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
        ApiEndpoints.postComments(postId),
        data: {'content': content.trim()},
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        // Tăng đếm comment trên post
        final post = _posts.firstWhere((p) => p.id == postId, orElse: () => _selectedPost!);
        post.commentsCount += 1;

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
