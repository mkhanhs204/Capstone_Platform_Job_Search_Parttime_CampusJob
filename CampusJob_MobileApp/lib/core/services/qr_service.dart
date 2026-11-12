import 'dart:convert';

class QrCheckInData {
  final int applicationId;
  final int jobTimeSlotId;
  final String studentId;
  final DateTime timestamp;
  final String type; // CHECK_IN | CHECK_OUT

  QrCheckInData({
    required this.applicationId,
    required this.jobTimeSlotId,
    required this.studentId,
    required this.timestamp,
    required this.type,
  });

  String toPayloadString() {
    return jsonEncode({
      'appId': applicationId,
      'slotId': jobTimeSlotId,
      'sId': studentId,
      'ts': timestamp.toIso8601String(),
      'type': type,
    });
  }

  static QrCheckInData? parsePayload(String raw) {
    try {
      final map = jsonDecode(raw);
      if (map is Map) {
        return QrCheckInData(
          applicationId: map['appId'] ?? 0,
          jobTimeSlotId: map['slotId'] ?? 0,
          studentId: map['sId'] ?? '',
          timestamp: DateTime.tryParse(map['ts'] ?? '') ?? DateTime.now(),
          type: map['type'] ?? 'CHECK_IN',
        );
      }
      return null;
    } catch (_) {
      return null;
    }
  }
}

class QrService {
  /// Sinh chuỗi mã QR Check-In cho ca làm việc của sinh viên (Mobile-Only)
  static String generateAttendanceQrString({
    required int applicationId,
    required int jobTimeSlotId,
    required String studentId,
    bool isCheckOut = false,
  }) {
    final data = QrCheckInData(
      applicationId: applicationId,
      jobTimeSlotId: jobTimeSlotId,
      studentId: studentId,
      timestamp: DateTime.now(),
      type: isCheckOut ? 'CHECK_OUT' : 'CHECK_IN',
    );
    return data.toPayloadString();
  }
}
