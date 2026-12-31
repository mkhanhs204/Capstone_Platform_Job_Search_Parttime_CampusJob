import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../providers/auth_provider.dart';
import 'job_map_explorer_screen.dart';

/// "Xem đường đi" dành cho ứng viên và khách; việc từ xa và việc dự án
/// không có chuyện đi lại theo giờ ca.
bool canShowJobRoute(
  BuildContext context, {
  required bool isRemote,
  required int jobType,
}) {
  final user = context.watch<AuthProvider?>()?.currentUser;
  return (user == null || user.isJobSeeker) && !isRemote && jobType != 3;
}

/// Lối vào chung: mở bản đồ và vẽ thẳng đường đến việc này.
/// Đủ ca, ngày và giờ vào thì vẽ luôn; [second] mở thẳng bước tìm ca 2.
void openJobRoute(
  BuildContext context,
  int jobId, {
  String? shiftRef,
  String? workDate,
  String? startTime,
  String? endTime,
  bool second = false,
}) {
  Navigator.push(
    context,
    MaterialPageRoute(
      builder: (_) => JobMapExplorerScreen(
        initialJourneyJobId: jobId,
        initialShiftRef: shiftRef,
        initialWorkDate: workDate,
        initialStartTime: startTime,
        initialEndTime: endTime,
        initialSecondShift: second,
      ),
    ),
  );
}
