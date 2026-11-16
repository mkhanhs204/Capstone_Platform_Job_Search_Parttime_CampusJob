/// Tiện ích chuẩn hóa nội dung HTML / Rich Text (từ Web Editor hoặc copy-paste)
/// sang văn bản thuần sạch và danh sách ảnh nhúng để hiển thị trên Flutter.
class HtmlTextFormatter {
  HtmlTextFormatter._();

  static final RegExp _imgSrcRegex = RegExp(
    r'''<img\b[^>]*\bsrc\s*=\s*(?:"([^"]+)"|'([^']+)')''',
    caseSensitive: false,
  );

  static final RegExp _plainImageUrlRegex = RegExp(
    r'''https?:\/\/[^\s<>"{}|\\^`\[\]]+?(?:\.(?:png|jpe?g|gif|webp)(?:\?[^\s<>"{}|\\^`\[\]]*)?|res\.cloudinary\.com\/[^\s<>"{}|\\^`\[\]]+)''',
    caseSensitive: false,
  );

  static final RegExp _scriptOrStyleRegex = RegExp(
    r'<(script|style)\b[^>]*>[\s\S]*?<\/\1>',
    caseSensitive: false,
  );

  static final RegExp _brRegex = RegExp(r'<br\s*/?>', caseSensitive: false);
  static final RegExp _blockCloseRegex = RegExp(
    r'</(?:p|div|h[1-6]|blockquote|pre|tr|article|section)>',
    caseSensitive: false,
  );
  static final RegExp _liOpenRegex = RegExp(r'<li\b[^>]*>', caseSensitive: false);
  static final RegExp _anyTagRegex = RegExp(r'<[^>]+>');
  static final RegExp _entityRegex = RegExp(
    r'&(#[0-9]+|#x[0-9a-fA-F]+|[a-zA-Z]+);',
  );

  static const Map<String, String> _namedEntities = {
    'nbsp': ' ',
    'amp': '&',
    'lt': '<',
    'gt': '>',
    'quot': '"',
    'apos': "'",
    'ldquo': '"',
    'rdquo': '"',
    'lsquo': "'",
    'rsquo': "'",
    'ndash': '–',
    'mdash': '—',
    'hellip': '…',
    'bull': '•',
  };

  /// Giải mã các HTML entity trong một lượt duyệt để tránh giải mã lồng nhau ngoài ý muốn.
  static String decodeHtmlEntities(String input) {
    if (!input.contains('&')) return input;
    return input.replaceAllMapped(_entityRegex, (match) {
      final token = match.group(1)!;
      final lower = token.toLowerCase();
      if (_namedEntities.containsKey(lower)) {
        return _namedEntities[lower]!;
      }
      if (lower.startsWith('#x')) {
        final codePoint = int.tryParse(lower.substring(2), radix: 16);
        if (codePoint != null && codePoint > 0 && codePoint <= 0x10FFFF) {
          return String.fromCharCode(codePoint);
        }
      } else if (token.startsWith('#')) {
        final codePoint = int.tryParse(token.substring(1));
        if (codePoint != null && codePoint > 0 && codePoint <= 0x10FFFF) {
          return String.fromCharCode(codePoint);
        }
      }
      return match.group(0)!;
    });
  }

  /// Trích xuất danh sách URL ảnh từ thẻ `<img>` hoặc URL ảnh trực tiếp trong nội dung.
  static List<String> extractImageUrls(String? raw) {
    if (raw == null || raw.isEmpty) return const [];
    final urls = <String>[];
    final seen = <String>{};

    void addIfValid(String? candidate) {
      if (candidate == null) return;
      final cleaned = decodeHtmlEntities(candidate.trim());
      if (cleaned.isEmpty || cleaned.startsWith('blob:')) return;
      if (seen.add(cleaned)) {
        urls.add(cleaned);
      }
    }

    for (final m in _imgSrcRegex.allMatches(raw)) {
      addIfValid(m.group(1) ?? m.group(2));
    }

    final withoutTags = raw.replaceAll(_anyTagRegex, ' ');
    for (final m in _plainImageUrlRegex.allMatches(withoutTags)) {
      addIfValid(m.group(0));
    }

    return urls;
  }

  /// Loại bỏ thẻ HTML, chuẩn hóa xuống dòng và giải mã HTML entities thành văn bản thuần.
  static String toPlainText(
    String? raw, {
    List<String> stripImageUrls = const [],
  }) {
    if (raw == null || raw.isEmpty) return '';

    var text = raw.replaceAll('\r\n', '\n').replaceAll('\r', '\n');
    text = text.replaceAll(_scriptOrStyleRegex, '');
    text = text.replaceAll(_brRegex, '\n');
    text = text.replaceAll(_blockCloseRegex, '\n');
    text = text.replaceAll(_liOpenRegex, '\n• ');
    text = text.replaceAll(_anyTagRegex, '');
    text = decodeHtmlEntities(text);
    text = text.replaceAll('\u00A0', ' ');

    for (final url in stripImageUrls) {
      if (url.isNotEmpty) {
        text = text.replaceAll(url, '');
      }
    }

    final lines = text
        .split('\n')
        .map((line) => line.replaceAll(RegExp(r'[ \t]{2,}'), ' ').trim())
        .toList();

    final joined = lines.join('\n').replaceAll(RegExp(r'\n{3,}'), '\n\n');
    return joined.trim();
  }
}
