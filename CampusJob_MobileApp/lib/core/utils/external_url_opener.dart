import 'package:url_launcher/url_launcher.dart';

/// Tiện ích mở URL ngoài (Google Maps, tài liệu PDF, Portfolio, trang web CampusJob).
class ExternalUrlOpener {
  ExternalUrlOpener._();

  static Future<bool> open(String rawUrl) async {
    final uri = Uri.tryParse(rawUrl.trim());
    if (uri == null ||
        !(uri.scheme == 'http' || uri.scheme == 'https') ||
        uri.host.isEmpty) {
      return false;
    }

    try {
      return await launchUrl(uri, mode: LaunchMode.externalApplication);
    } catch (_) {
      return false;
    }
  }
}
