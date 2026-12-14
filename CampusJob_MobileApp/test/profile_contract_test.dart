import 'dart:async';
import 'dart:convert';

import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/screens/profile/profile_workspace_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

class ProfileFixture {
  final dio = Dio();
  int previewReads = 0;
  bool failPreview = false;
  Completer<void>? delayNextPreview;
  final writes = <RequestOptions>[];
  final workspace = <String, dynamic>{
    'selfIntroduction': 'Bản cũ',
    'skills': [
      {'skillId': 2, 'name': 'Excel', 'proficiencyLevel': null},
    ],
    'workExperiences': [
      {
        'id': 11,
        'role': 'Thu ngân',
        'organization': 'Campus',
        'employmentType': 4,
        'startDate': '2025-01-01',
        'isCurrent': true,
        'version': 'web-version',
      },
    ],
  };
  late final profile = ProfileProvider(dio: dio);
  Completer<void>? waitForSave;
  ProfileFixture() {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (request, handler) async {
          dynamic data = <String, dynamic>{};
          if (request.method != 'GET') {
            writes.add(request);
            await waitForSave?.future;
            if (request.path == ApiEndpoints.profileSkills) {
              workspace['skills'] = [
                for (final skill in request.data['skills'])
                  {
                    ...skill as Map,
                    'name': skill['skillId'] == 2 ? 'Excel' : 'Dart',
                  },
              ];
            } else if (request.path == ApiEndpoints.profileSelfIntroduction) {
              workspace['selfIntroduction'] = request.data['selfIntroduction'];
            } else if (request.path.startsWith(ApiEndpoints.workExperiences)) {
              workspace['workExperiences'] = request.method == 'DELETE'
                  ? []
                  : [
                      {
                        ...request.data as Map,
                        'id': 11,
                        'version': 'new-version',
                      },
                    ];
            }
          } else if (request.path == ApiEndpoints.profileSkillOptions) {
            data = [
              {'skillId': 2, 'name': 'Excel'},
              {'skillId': 7, 'name': 'Dart'},
            ];
          } else if (request.path == ApiEndpoints.profileWorkspace ||
              request.path == ApiEndpoints.profilePreview) {
            data = jsonDecode(jsonEncode(workspace));
            if (request.path == ApiEndpoints.profilePreview) {
              previewReads++;
              final delay = delayNextPreview;
              delayNextPreview = null;
              if (delay != null) await delay.future;
              if (failPreview) {
                handler.reject(DioException(requestOptions: request));
                return;
              }
            }
          }
          handler.resolve(
            Response(
              requestOptions: request,
              data: data,
              statusCode: switch (request.method) {
                'POST' => 201,
                'DELETE' => 204,
                _ => 200,
              },
            ),
          );
        },
      ),
    );
  }

  Future<void> open(WidgetTester tester, {int tab = 2}) async {
    await tester.binding.setSurfaceSize(const Size(430, 940));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider(create: (_) => AuthProvider(dio: dio)),
          ChangeNotifierProvider.value(value: profile),
        ],
        child: MaterialApp(home: ProfileWorkspaceScreen(initialTab: tab)),
      ),
    );
    await tester.pumpAndSettle();
  }
}

Future<void> tap(WidgetTester t, Finder finder) async {
  await t.ensureVisible(finder);
  await t.tap(finder);
  await t.pumpAndSettle();
}

void main() {
  test(
    'late preview cannot replace a newer revision or cross sessions',
    () async {
      final f = ProfileFixture();
      final wait = Completer<void>();
      f.delayNextPreview = wait;
      final old = f.profile.fetchPublicPreview();
      await Future<void>.delayed(Duration.zero);
      await f.profile.updateSelfIntroduction('Đã sửa');
      final current = f.profile.fetchPublicPreview();
      expect((await current).selfIntroduction, 'Đã sửa');
      wait.complete();
      expect((await old).selfIntroduction, 'Bản cũ');
      expect(f.profile.fetchPublicPreview(), same(current));
      f.profile.clearState();
      f.workspace['selfIntroduction'] = 'Phiên mới';
      expect(
        (await f.profile.fetchPublicPreview()).selfIntroduction,
        'Phiên mới',
      );
    },
  );
  testWidgets('preview reloads once after saving intro, skill and experience', (
    t,
  ) async {
    final f = ProfileFixture();
    await f.open(t, tab: 0);
    await tap(t, find.text('Xem trước'));
    expect(find.text('Bản cũ'), findsOneWidget);
    await tap(t, find.widgetWithText(Tab, 'Giới thiệu'));
    await t.enterText(find.byType(TextField).first, 'Bản mới');
    await tap(t, find.text('Lưu giới thiệu'));
    await tap(t, find.text('Xem trước'));
    expect(find.text('Bản mới'), findsOneWidget);
    expect(find.text('Bản cũ'), findsNothing);
    expect(f.previewReads, 2);
    await tap(t, find.text('Kỹ năng & Kinh nghiệm'));
    await tap(t, find.byType(DropdownButtonFormField<int>));
    await tap(t, find.text('Dart').last);
    await tap(t, find.text('Thêm / Cập nhật kỹ năng'));
    await tap(t, find.byIcon(Icons.edit_outlined));
    await t.enterText(
      find
          .descendant(
            of: find.byType(AlertDialog),
            matching: find.byType(TextField),
          )
          .first,
      'Gia sư',
    );
    await tap(t, find.text('Lưu'));
    await tap(t, find.text('Xem trước'));
    expect(find.textContaining('Dart'), findsWidgets);
    expect(find.textContaining('Gia sư'), findsWidgets);
  });
  testWidgets('preview retry does not erase the draft or reuse old data', (
    t,
  ) async {
    final f = ProfileFixture()..failPreview = true;
    await f.open(t, tab: 0);
    await t.enterText(find.byType(TextField).first, 'Chưa lưu');
    await tap(t, find.text('Xem trước'));
    expect(find.text('Thử lại'), findsOneWidget);
    f.failPreview = false;
    await tap(t, find.text('Thử lại'));
    expect(find.text('Bản cũ'), findsOneWidget);
    await tap(t, find.widgetWithText(Tab, 'Giới thiệu'));
    expect(find.text('Chưa lưu'), findsOneWidget);
    expect(f.writes, isEmpty);
  });
  testWidgets('add and update skill without rewriting the ungraded Web skill', (
    t,
  ) async {
    final f = ProfileFixture();
    await f.open(t);
    await tap(t, find.byType(DropdownButtonFormField<int>));
    await tap(t, find.text('Dart').last);
    await tap(t, find.text('Thêm / Cập nhật kỹ năng'));
    expect(f.writes.last.data, {
      'skills': [
        {'skillId': 2, 'proficiencyLevel': null},
        {'skillId': 7, 'proficiencyLevel': 1},
      ],
    });
    await tap(t, find.byType(DropdownButtonFormField<String>));
    await tap(t, find.text('Thành thạo').last);
    await tap(t, find.text('Thêm / Cập nhật kỹ năng'));
    expect(f.profile.profile!.skills.last.proficiencyLevel, 'ADVANCED');
    expect(f.writes.last.data['skills'][1]['proficiencyLevel'], 2);
    t.widget<Chip>(find.byType(Chip).last).onDeleted!();
    await t.pumpAndSettle();
    await tap(t, find.text('Gỡ kỹ năng'));
    expect(f.writes.last.data['skills'], [
      {'skillId': 2, 'proficiencyLevel': null},
    ]);
  });
  testWidgets(
    'edit Web OTHER, keep version, submit once and safely dispose focused dialog',
    (t) async {
      final f = ProfileFixture();
      await f.open(t);
      await tap(t, find.byIcon(Icons.edit_outlined));
      expect(find.text('Khác'), findsOneWidget);
      await t.enterText(
        find
            .descendant(
              of: find.byType(AlertDialog),
              matching: find.byType(TextField),
            )
            .first,
        'Gia sư',
      );
      f.waitForSave = Completer();
      await t.tap(find.text('Lưu'));
      await t.pump();
      await t.tap(find.text('Lưu'));
      await t.pump();
      f.waitForSave!.complete();
      await t.pumpAndSettle();
      expect(t.takeException(), isNull);
      final r = f.writes.single;
      expect(r.method, 'PUT');
      expect(r.data['employmentType'], 4);
      expect(r.data['version'], 'web-version');
      expect(f.profile.profile!.workExperiences.single.role, 'Gia sư');
    },
  );
  testWidgets(
    'cancel, create ongoing part-time experience then delete using server version',
    (t) async {
      final f = ProfileFixture();
      await f.open(t);
      await tap(t, find.text('Thêm'));
      final fields = find.descendant(
        of: find.byType(AlertDialog),
        matching: find.byType(TextField),
      );
      await t.enterText(fields.first, 'Test');
      await tap(t, find.text('Hủy'));
      expect(t.takeException(), isNull);
      await tap(t, find.text('Thêm'));
      await t.enterText(fields.first, 'Phục vụ');
      await t.enterText(fields.at(1), 'Campus');
      await tap(t, find.text('Đang làm việc tại đây'));
      await tap(t, find.text('Lưu'));
      expect(t.takeException(), isNull);
      expect(f.writes.single.data['employmentType'], 1);
      expect(f.writes.single.data['endDate'], isNull);
      await tap(t, find.byIcon(Icons.delete_outline).first);
      await tap(t, find.text('Xóa kinh nghiệm'));
      expect(f.writes.last.queryParameters['version'], 'new-version');
      expect(f.profile.profile!.workExperiences, isEmpty);
    },
  );
}
