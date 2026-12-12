import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/models/community_model.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/community_provider.dart';
import 'package:campusjob_mobileapp/screens/community/community_feed_screen.dart';
import 'package:campusjob_mobileapp/screens/community/create_post_screen.dart';
import 'package:campusjob_mobileapp/screens/community/post_detail_screen.dart';

class _RecordingAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) handler;
  final List<RequestOptions> requests = [];

  _RecordingAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    return handler(options);
  }

  @override
  void close({bool force = false}) {}
}

ResponseBody _json(dynamic body, {int status = 200}) {
  return ResponseBody.fromString(
    jsonEncode(body),
    status,
    headers: {
      Headers.contentTypeHeader: ['application/json; charset=utf-8'],
    },
  );
}

ResponseBody _empty({int status = 204}) {
  return ResponseBody.fromString('', status);
}

class _FakeAuthProvider extends AuthProvider {
  _FakeAuthProvider(this._user);

  final UserAuthDto? _user;

  @override
  UserAuthDto? get currentUser => _user;

  @override
  bool get isAuthenticated => _user != null;
}

UserAuthDto _sampleUser({String id = 'user-owner'}) {
  return UserAuthDto(
    id: id,
    username: 'cuong_sv',
    email: 'cuong@fpt.edu.vn',
    fullName: 'Trương Trần Cường',
    role: 'JOBSEEKER',
    accountStatus: 'ACTIVE',
  );
}

Map<String, dynamic> _postJson({
  required int id,
  required String authorId,
  required String authorName,
  required String content,
  String type = 'TIP',
}) {
  return {
    'id': id,
    'authorId': authorId,
    'authorName': authorName,
    'authorRole': 'JOBSEEKER',
    'type': type,
    'content': content,
    'likesCount': 2,
    'commentsCount': 0,
    'isLiked': false,
    'createdAtUtc': '2026-12-10T08:00:00Z',
  };
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('CommunityProvider updatePost & deletePost', () {
    test('updatePost sends PUT with existing + new uploaded images and keeps active filter', () async {
      final tempDir = await Directory.systemTemp.createTemp('community_test_');
      final newImg = File('${tempDir.path}${Platform.pathSeparator}sample.png');
      await newImg.writeAsBytes([137, 80, 78, 71, 13, 10, 26, 10]);

      try {
        var serverPosts = <Map<String, dynamic>>[
          _postJson(
            id: 101,
            authorId: 'user-owner',
            authorName: 'Cường',
            content: 'Nội dung cũ',
            type: 'TIP',
          ),
        ];

        final adapter = _RecordingAdapter((opts) {
          if (opts.path == '/community/posts/upload-image' &&
              opts.method == 'POST') {
            return _json({'imageUrl': 'https://cdn.example.com/new.png'});
          }
          if (opts.path == '/community/posts/101' && opts.method == 'PUT') {
            final data = opts.data as Map<String, dynamic>;
            serverPosts = [
              _postJson(
                id: 101,
                authorId: 'user-owner',
                authorName: 'Cường',
                content: data['content'] as String,
                type: data['type'] == 2 ? 'WARNING' : 'TIP',
              ),
            ];
            return _empty(status: 204);
          }
          if (opts.path == '/community/posts' && opts.method == 'GET') {
            return _json({'items': serverPosts});
          }
          return _json({});
        });

        final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
          ..httpClientAdapter = adapter;
        final provider = CommunityProvider(dio: dio);

        await provider.fetchPosts(typeFilter: 'WARNING');
        final ok = await provider.updatePost(
          postId: 101,
          content: 'Nội dung mới đã chỉnh sửa',
          postType: 'WARNING',
          existingImageUrls: ['https://cdn.example.com/old.jpg'],
          newImageFiles: [newImg],
        );

        expect(ok, isTrue);
        final putReq = adapter.requests.firstWhere((r) => r.method == 'PUT');
        expect(putReq.path, '/community/posts/101');
        final payload = putReq.data as Map<String, dynamic>;
        expect(payload['type'], 2);
        expect(
          payload['content'],
          contains('Nội dung mới đã chỉnh sửa'),
        );
        expect(
          payload['content'],
          contains('https://cdn.example.com/old.jpg'),
        );
        expect(
          payload['content'],
          contains('https://cdn.example.com/new.png'),
        );

        // Verify refresh preserved active filter
        final getReqs =
            adapter.requests.where((r) => r.method == 'GET').toList();
        expect(getReqs.last.queryParameters['type'], 'WARNING');
        expect(provider.posts.single.displayContent, 'Nội dung mới đã chỉnh sửa');
        expect(provider.posts.single.type, 'WARNING');
        expect(provider.posts.single.displayImages, [
          'https://cdn.example.com/old.jpg',
          'https://cdn.example.com/new.png',
        ]);
      } finally {
        await tempDir.delete(recursive: true);
      }
    });

    test('deletePost sends DELETE and removes post from local state', () async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path == '/community/posts' && opts.method == 'GET') {
          return _json({
            'items': [
              _postJson(
                id: 101,
                authorId: 'user-owner',
                authorName: 'Cường',
                content: 'Bài của tôi',
              ),
              _postJson(
                id: 102,
                authorId: 'other-user',
                authorName: 'Khánh',
                content: 'Bài người khác',
              ),
            ],
          });
        }
        if (opts.path == '/community/posts/101' && opts.method == 'DELETE') {
          return _empty(status: 204);
        }
        return _json({});
      });

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final provider = CommunityProvider(dio: dio);

      await provider.fetchPosts();
      expect(provider.posts.length, 2);

      final ok = await provider.deletePost(101);
      expect(ok, isTrue);
      expect(provider.posts.map((p) => p.id).toList(), [102]);
      expect(
        adapter.requests.any(
          (r) => r.method == 'DELETE' && r.path == '/community/posts/101',
        ),
        isTrue,
      );
    });

    test('deletePost returns false and preserves post on error', () async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path == '/community/posts' && opts.method == 'GET') {
          return _json({
            'items': [
              _postJson(
                id: 101,
                authorId: 'user-owner',
                authorName: 'Cường',
                content: 'Bài của tôi',
              ),
            ],
          });
        }
        if (opts.path == '/community/posts/101' && opts.method == 'DELETE') {
          return _json({'message': 'Không có quyền xóa bài viết này.'},
              status: 403);
        }
        return _json({});
      });

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final provider = CommunityProvider(dio: dio);

      await provider.fetchPosts();
      final ok = await provider.deletePost(101);
      expect(ok, isFalse);
      expect(provider.posts.length, 1);
      expect(provider.errorMessage, contains('Không có quyền'));
    });
  });

  group('Community UI Edit & Delete flows', () {
    testWidgets('Feed shows edit/delete menu only on own posts and deletes on confirm',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path == '/community/posts' && opts.method == 'GET') {
          return _json({
            'items': [
              _postJson(
                id: 11,
                authorId: 'user-owner',
                authorName: 'Cường',
                content: 'Bài viết của tôi',
              ),
              _postJson(
                id: 12,
                authorId: 'user-other',
                authorName: 'Khánh',
                content: 'Bài viết của người khác',
              ),
            ],
          });
        }
        if (opts.path == '/community/posts/11' && opts.method == 'DELETE') {
          return _empty(status: 204);
        }
        return _json({});
      });

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final communityProvider = CommunityProvider(dio: dio);
      final authProvider = _FakeAuthProvider(_sampleUser(id: 'user-owner'));

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: authProvider),
            ChangeNotifierProvider<CommunityProvider>.value(
                value: communityProvider),
          ],
          child: const MaterialApp(home: CommunityFeedScreen()),
        ),
      );
      await tester.pumpAndSettle();

      // Own post has 3-dot menu; other user's post does NOT
      expect(find.byKey(const Key('post_card_menu_11')), findsOneWidget);
      expect(find.byKey(const Key('post_card_menu_12')), findsNothing);

      // Open menu -> Delete -> Confirm
      await tester.tap(find.byKey(const Key('post_card_menu_11')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('post_card_delete_11')));
      await tester.pumpAndSettle();

      expect(find.text('Xóa bài viết?'), findsOneWidget);
      await tester.tap(find.text('Xóa bài viết'));
      await tester.pumpAndSettle();

      expect(find.text('Bài viết của tôi'), findsNothing);
      expect(find.text('Bài viết của người khác'), findsOneWidget);
      expect(
        adapter.requests
            .any((r) => r.method == 'DELETE' && r.path == '/community/posts/11'),
        isTrue,
      );
    });

    testWidgets('PostDetailScreen allows owner to edit post and reflects changes immediately',
        (tester) async {
      var currentContent = 'Nội dung ban đầu';
      final adapter = _RecordingAdapter((opts) {
        if (opts.path == '/community/posts/21/comments' &&
            opts.method == 'GET') {
          return _json({'items': []});
        }
        if (opts.path == '/community/posts/21' && opts.method == 'PUT') {
          currentContent = (opts.data as Map<String, dynamic>)['content'] as String;
          return _empty(status: 204);
        }
        if (opts.path == '/community/posts' && opts.method == 'GET') {
          return _json({
            'items': [
              _postJson(
                id: 21,
                authorId: 'user-owner',
                authorName: 'Cường',
                content: currentContent,
                type: 'EXPERIENCE',
              ),
            ],
          });
        }
        return _json({});
      });

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final communityProvider = CommunityProvider(dio: dio);
      await tester.runAsync(() => communityProvider.fetchPosts());
      final authProvider = _FakeAuthProvider(_sampleUser(id: 'user-owner'));

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: authProvider),
            ChangeNotifierProvider<CommunityProvider>.value(
                value: communityProvider),
          ],
          child: MaterialApp(
            home: PostDetailScreen(post: communityProvider.posts.first),
          ),
        ),
      );
      await tester.pumpAndSettle();

      // Owner sees menu, NOT report button
      expect(find.byKey(const Key('post_detail_owner_menu')), findsOneWidget);
      expect(find.text('Báo cáo bài đăng'), findsNothing);

      // Tap edit
      await tester.tap(find.byKey(const Key('post_detail_owner_menu')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('post_detail_edit_action')));
      await tester.pumpAndSettle();

      expect(find.byType(CreatePostScreen), findsOneWidget);
      expect(find.text('Chỉnh sửa bài viết'), findsOneWidget);
      expect(find.text('Lưu thay đổi'), findsOneWidget);

      await tester.enterText(
        find.byType(TextField),
        'Nội dung đã cập nhật mới',
      );
      await tester.pump();
      await tester.ensureVisible(find.byKey(const Key('submit_post_button')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('submit_post_button')));
      await tester.pumpAndSettle();

      // Returned to PostDetailScreen with updated text displayed
      expect(find.byType(PostDetailScreen), findsOneWidget);
      expect(find.text('Nội dung đã cập nhật mới'), findsOneWidget);
    });

    testWidgets('PostDetailScreen hides owner menu for non-owner and shows report button',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path == '/community/posts/31/comments' &&
            opts.method == 'GET') {
          return _json({'items': []});
        }
        return _json({});
      });

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final communityProvider = CommunityProvider(dio: dio);
      final authProvider = _FakeAuthProvider(_sampleUser(id: 'user-owner'));
      final otherPost = CommunityPost.fromJson(
        _postJson(
          id: 31,
          authorId: 'another-user',
          authorName: 'Bạn A',
          content: 'Chia sẻ kinh nghiệm',
        ),
      );

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: authProvider),
            ChangeNotifierProvider<CommunityProvider>.value(
                value: communityProvider),
          ],
          child: MaterialApp(home: PostDetailScreen(post: otherPost)),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('post_detail_owner_menu')), findsNothing);
      expect(find.text('Báo cáo bài đăng'), findsOneWidget);
    });
  });
}
