import '../../core/utils/date_formatter.dart';
import '../../models/application_model.dart';

// Deadlines on the job board are in Vietnam time regardless of device settings.
String offerTime(String? value) {
  final date = DateFormatter.tryParseUtc(value)?.add(const Duration(hours: 7));
  if (date == null) return '--';
  String two(int n) => n.toString().padLeft(2, '0');
  return '${two(date.hour)}:${two(date.minute)} · ${two(date.day)}/${two(date.month)}/${date.year}';
}

String? offerNotice(OfferTiming offer) {
  if (offer.status != 'OFFERED') return null;
  if (offer.pastResponse) return 'Lời mời đã hết hạn phản hồi.';
  if (!offer.hasValidOfferTerms) return 'Thời hạn lời mời chưa hợp lệ.';
  if (offer.canAcceptNow) {
    final cutoff = offer.recruitmentEnd;
    if (cutoff != null && offer.responseEnd?.isAfter(cutoff) == true) {
      return 'Hãy xác nhận trước khi tin hết hạn tuyển lúc ${offerTime(offer.recruitmentExpiresAtUtc)}.';
    }
    return null;
  }
  final reason =
      offer.confirmBlockedReason ??
      (offer.pastRecruitment ? 'JOB_EXPIRED' : null);
  final message = switch (reason) {
    'JOB_EXPIRED' => 'Tin đã hết hạn tuyển nên bạn không thể nhận việc.',
    'JOB_CLOSED' => 'Nhà tuyển dụng đã đóng tin nên bạn không thể nhận việc.',
    'JOB_REJECTED' =>
      'Tin không còn đáp ứng điều kiện kiểm duyệt nên bạn không thể nhận việc.',
    'CONFIRMED_SHIFT_CONFLICT' => 'Bạn đã nhận một ca khác trùng lịch.',
    _ => 'Hiện bạn không thể xác nhận nhận việc.',
  };
  if (!offer.canDeclineNow) return message;
  final end = offer.effectiveDeadlineUtc;
  return end == null
      ? '$message Bạn vẫn có thể từ chối.'
      : '$message Bạn vẫn có thể từ chối trước ${offerTime(end)}.';
}
