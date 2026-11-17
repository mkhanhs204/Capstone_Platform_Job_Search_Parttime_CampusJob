import 'dart:io';

/// Tiện ích mở URL ngoài (tài liệu PDF, liên kết Portfolio, trang web CampusJob).
class ExternalUrlOpener {
  ExternalUrlOpener._();

  static Future<bool> open(String rawUrl) async {
    final uri = Uri.tryParse(rawUrl.trim());
    if (uri == null ||
        !(uri.scheme == 'http' || uri.scheme == 'https') ||
        uri.host.isEmpty) {
      return false;
    }

    final safeUrl = uri.toString();
    try {
      if (Platform.isWindows) {
        await Process.start('cmd', ['/c', 'start', '', safeUrl]);
        return true;
      }
      if (Platform.isMacOS) {
        await Process.start('open', [safeUrl]);
        return true;
      }
      if (Platform.isLinux) {
        await Process.start('xdg-open', [safeUrl]);
        return true;
      }
    } catch (_) {}
    return false;
  }
}
