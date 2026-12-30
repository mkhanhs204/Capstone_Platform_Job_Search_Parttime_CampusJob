import 'dart:async';
import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/recruiter_ui_kit.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/status_badge.dart';

class RecruiterCandidateDetailScreen extends StatefulWidget {
  final int jobId;
  final int applicationId;
  final List<RecruiterCandidateItemDto> siblingApplications;

  const RecruiterCandidateDetailScreen({
    super.key,
    required this.jobId,
    required this.applicationId,
    this.siblingApplications = const [],
  });

  @override
  State<RecruiterCandidateDetailScreen> createState() =>
      _RecruiterCandidateDetailScreenState();
}

class _RecruiterCandidateDetailScreenState
    extends State<RecruiterCandidateDetailScreen>
    with SingleTickerProviderStateMixin {
  late int _activeApplicationId;
  late List<RecruiterCandidateItemDto> _siblings;
  late final TabController _tabController;
  bool _loadingCv = false;
  final Map<int, String> _evidenceUrlCache = {};
  final Set<int> _loadingEvidenceIds = {};
  Timer? _aiPollTimer;
  int _aiPollTicks = 0;

  @override
  void initState() {
    super.initState();
    _activeApplicationId = widget.applicationId;
    _siblings = List<RecruiterCandidateItemDto>.from(widget.siblingApplications);
    _tabController = TabController(length: 4, vsync: this);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadCandidateAndSiblings();
    });
  }

  @override
  void dispose() {
    _stopAiPolling();
    _tabController.dispose();
    super.dispose();
  }

  static bool _isAiInProgress(String? status) {
    final upper = (status ?? '').trim().toUpperCase();
    return upper == 'PENDING' ||
        upper == 'PROCESSING' ||
        upper == '0' ||
        upper == '1';
  }

  void _stopAiPolling() {
    _aiPollTimer?.cancel();
    _aiPollTimer = null;
    _aiPollTicks = 0;
  }

  void _syncAiPolling(String? aiStatus) {
    if (!mounted) return;
    if (!_isAiInProgress(aiStatus)) {
      _stopAiPolling();
      return;
    }
    if (_aiPollTimer != null) return;
    _aiPollTicks = 0;
    _aiPollTimer = Timer.periodic(const Duration(seconds: 5), (timer) async {
      if (!mounted) {
        timer.cancel();
        return;
      }
      _aiPollTicks++;
      if (_aiPollTicks > 12) {
        _stopAiPolling();
        return;
      }
      final updated = await context
          .read<RecruiterProvider>()
          .fetchCandidateDetailSilent(widget.jobId, _activeApplicationId);
      if (!mounted) return;
      if (updated != null && !_isAiInProgress(updated.aiScreeningStatus)) {
        _stopAiPolling();
      }
    });
  }

  Future<void> _loadCandidateAndSiblings(
      {bool forceReloadSiblings = false}) async {
    final rec = context.read<RecruiterProvider>();
    await rec.fetchCandidateDetail(widget.jobId, _activeApplicationId);
    if (!mounted) return;
    final detail = rec.selectedCandidate;
    _syncAiPolling(detail?.aiScreeningStatus);
    if (detail != null &&
        !detail.isProjectDeadline &&
        (forceReloadSiblings || _siblings.isEmpty)) {
      final loaded = await rec.fetchSiblingApplicationsForCandidate(
        widget.jobId,
        detail.jobSeekerId,
      );
      if (mounted && loaded.isNotEmpty) {
        setState(() => _siblings = loaded);
      }
    }
  }

  Future<void> _refreshSiblingsIfNeeded() async {
    final rec = context.read<RecruiterProvider>();
    final detail = rec.selectedCandidate;
    if (detail == null || detail.isProjectDeadline) return;
    final loaded = await rec.fetchSiblingApplicationsForCandidate(
      widget.jobId,
      detail.jobSeekerId,
    );
    if (mounted && loaded.isNotEmpty) {
      setState(() => _siblings = loaded);
    }
  }

  void _switchApplication(int nextApplicationId) {
    if (nextApplicationId == _activeApplicationId) return;
    _stopAiPolling();
    setState(() {
      _activeApplicationId = nextApplicationId;
      _evidenceUrlCache.clear();
      _loadingEvidenceIds.clear();
    });
    context
        .read<RecruiterProvider>()
        .fetchCandidateDetail(widget.jobId, nextApplicationId)
        .then((_) {
      if (!mounted) return;
      _syncAiPolling(
        context.read<RecruiterProvider>().selectedCandidate?.aiScreeningStatus,
      );
    });
  }

  static String _starRatingLabel(int rating) {
    if (rating >= 5) return 'Xuất sắc';
    if (rating == 4) return 'Tốt';
    if (rating == 3) return 'Đạt yêu cầu';
    if (rating == 2) return 'Cần cải thiện';
    return 'Không hài lòng';
  }

  static ({String label, Color bg, Color fg}) _aiStatusStyle(String status) {
    final upper = status.trim().toUpperCase();
    if (upper == 'COMPLETED' || upper == '2') {
      return (
        label: 'Đã phân tích AI',
        bg: const Color(0xFFDCFCE7),
        fg: const Color(0xFF12793A),
      );
    }
    if (upper == 'PROCESSING' || upper == '1') {
      return (
        label: 'Đang xử lý AI...',
        bg: const Color(0xFFE6F0FF),
        fg: const Color(0xFF1E50DC),
      );
    }
    if (upper == 'PENDING' || upper == '0') {
      return (
        label: 'Đang chờ phân tích AI',
        bg: const Color(0xFFFFF3C4),
        fg: const Color(0xFF8A6A00),
      );
    }
    if (upper == 'FAILED' || upper == '3') {
      return (
        label: 'AI gián đoạn',
        bg: const Color(0xFFFCE7F3),
        fg: const Color(0xFFB4235A),
      );
    }
    if (upper == 'MANUAL_REVIEW' || upper == '4') {
      return (
        label: 'Cần xem thủ công',
        bg: const Color(0xFFFFF3C4),
        fg: const Color(0xFF8A6A00),
      );
    }
    if (upper == 'NOT_CONSENTED') {
      return (
        label: 'Ứng viên không dùng AI',
        bg: const Color(0xFFF1F5F9),
        fg: const Color(0xFF475569),
      );
    }
    return (
      label: 'Không yêu cầu AI',
      bg: const Color(0xFFF1F5F9),
      fg: const Color(0xFF475569),
    );
  }

  static bool _shouldShowStatusReasonBanner(RecruiterCandidateDetailDto c) {
    final raw = c.statusReason?.trim() ?? '';
    if (raw.isEmpty) return false;
    final st = c.status.trim().toUpperCase();
    // Không hiện khung "Lý do:" cho trạng thái mới nộp đơn bình thường
    if (st == 'PENDING' || st == 'OFFERED') return false;
    final upperRaw = raw.toUpperCase();
    if (upperRaw == 'JOBSEEKER_APPLIED' ||
        upperRaw == 'RECRUITER_SENT_OFFER' ||
        upperRaw == 'RECRUITER_OFFERED' ||
        upperRaw == 'OFFER_SENT') {
      return false;
    }
    return formatApplicationStatusReasonVi(raw) != null;
  }

  Future<void> _openCvAccess(
    RecruiterProvider rec,
    RecruiterCandidateDetailDto c,
  ) async {
    if (_loadingCv ||
        c.cvSnapshotUrl == null ||
        c.cvSnapshotUrl!.trim().isEmpty) {
      return;
    }
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _loadingCv = true);
    try {
      final signedUrl = await rec.fetchCandidateCvAccessUrl(
        widget.jobId,
        _activeApplicationId,
      );
      if (!mounted) return;
      if (signedUrl != null && signedUrl.isNotEmpty) {
        await _openExternalUrl(signedUrl);
      } else {
        messenger.showSnackBar(
          SnackBar(
            content: Text(
              rec.errorMessage ?? 'Không thể tạo liên kết bảo mật để xem CV.',
            ),
            backgroundColor: AppColors.error,
          ),
        );
      }
    } finally {
      if (mounted) {
        setState(() => _loadingCv = false);
      }
    }
  }

  Future<void> _showHistoricalReviewsSheet(RecruiterCandidateDetailDto c) async {
    final rec = context.read<RecruiterProvider>();
    bool isLoading = true;
    bool isLoadingMore = false;
    bool initialized = false;
    String? errorMsg;
    int currentPage = 1;
    int totalCount = c.totalReviewsCount;
    double? avgRating = c.averageRating?.toDouble();
    bool hasMore = false;
    List<CandidateHistoricalReviewDto> reviews = [];

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          Future<void> loadPage({required int page, bool append = false}) async {
            setSheetState(() {
              if (append) {
                isLoadingMore = true;
              } else {
                isLoading = true;
              }
              errorMsg = null;
            });
            final res = await rec.fetchCandidateHistoricalReviewsPage(
              widget.jobId,
              _activeApplicationId,
              pageNumber: page,
              pageSize: 20,
            );
            if (!ctx.mounted) return;
            setSheetState(() {
              isLoading = false;
              isLoadingMore = false;
              if (res != null) {
                currentPage = res.pageNumber;
                totalCount = res.totalReviewsCount;
                avgRating = res.averageRating ?? avgRating;
                hasMore = res.hasMore;
                if (append) {
                  final seen = reviews.map((r) => r.id).toSet();
                  reviews = [
                    ...reviews,
                    ...res.reviews
                        .where((r) => r.id == 0 || !seen.contains(r.id)),
                  ];
                } else {
                  reviews = res.reviews;
                }
              } else {
                errorMsg =
                    rec.errorMessage ?? 'Không thể tải danh sách đánh giá.';
              }
            });
          }

          if (!initialized) {
            initialized = true;
            Future.microtask(() => loadPage(page: 1));
          }

          return SafeArea(
            top: false,
            child: ConstrainedBox(
              constraints: BoxConstraints(
                maxHeight: MediaQuery.sizeOf(ctx).height * 0.80,
              ),
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    // Tiêu đề modal + nút đóng
                    Row(
                      children: [
                        const Expanded(
                          child: Text(
                            'Lịch sử đánh giá ứng viên',
                            style: TextStyle(
                              fontSize: 16.5,
                              fontWeight: FontWeight.w800,
                              color: AppColors.navy,
                            ),
                          ),
                        ),
                        IconButton(
                          tooltip: 'Tải lại',
                          onPressed: isLoading ? null : () => loadPage(page: 1),
                          icon: const Icon(Icons.refresh_rounded, size: 20),
                        ),
                        IconButton(
                          tooltip: 'Đóng',
                          onPressed: () => Navigator.pop(ctx),
                          icon: const Icon(Icons.close_rounded, size: 20),
                        ),
                      ],
                    ),
                    // Khung tóm tắt ứng viên giống Website
                    Container(
                      margin: const EdgeInsets.only(bottom: 12),
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(color: AppColors.rule),
                      ),
                      child: Row(
                        children: [
                          CircleAvatar(
                            radius: 22,
                            backgroundColor: const Color(0xFFFFF3C4),
                            foregroundImage: (c.avatarUrl != null &&
                                    c.avatarUrl!.isNotEmpty)
                                ? CachedNetworkImageProvider(
                                    ApiClient.resolveMediaUrl(c.avatarUrl!),
                                  )
                                : null,
                            child: Text(
                              c.fullName.isNotEmpty
                                  ? c.fullName[0].toUpperCase()
                                  : 'U',
                              style: const TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  c.fullName,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 14.5,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 2),
                                Text(
                                  isLoading
                                      ? 'Đang tải đánh giá...'
                                      : '$totalCount đánh giá · Dự án / Freelance / Online',
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                            ),
                          ),
                          Column(
                            crossAxisAlignment: CrossAxisAlignment.end,
                            children: [
                              Row(
                                mainAxisSize: MainAxisSize.min,
                                crossAxisAlignment: CrossAxisAlignment.baseline,
                                textBaseline: TextBaseline.alphabetic,
                                children: [
                                  const Icon(Icons.star_rounded,
                                      size: 19, color: Color(0xFFB88700)),
                                  const SizedBox(width: 2),
                                  Text(
                                    avgRating != null
                                        ? avgRating!.toStringAsFixed(1)
                                        : '—',
                                    style: const TextStyle(
                                      fontSize: 20,
                                      fontWeight: FontWeight.w900,
                                      color: Color(0xFFB88700),
                                    ),
                                  ),
                                  const Text(
                                    ' / 5',
                                    style: TextStyle(
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w600,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                    if (isLoading)
                      const Padding(
                        padding: EdgeInsets.symmetric(vertical: 32),
                        child: Center(child: CircularProgressIndicator()),
                      )
                    else if (errorMsg != null && reviews.isEmpty)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              errorMsg!,
                              style: const TextStyle(
                                color: AppColors.error,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                            const SizedBox(height: 8),
                            OutlinedButton.icon(
                              onPressed: () => loadPage(page: 1),
                              icon: const Icon(Icons.refresh_rounded, size: 16),
                              label: const Text('Thử lại'),
                            ),
                          ],
                        ),
                      )
                    else if (reviews.isEmpty)
                      const Padding(
                        padding: EdgeInsets.symmetric(vertical: 28),
                        child: Column(
                          children: [
                            Icon(Icons.rate_review_outlined,
                                size: 38, color: AppColors.textMuted),
                            SizedBox(height: 8),
                            Text(
                              'Chưa có đánh giá nào',
                              style: TextStyle(
                                fontSize: 14.5,
                                fontWeight: FontWeight.w700,
                                color: AppColors.navy,
                              ),
                            ),
                            SizedBox(height: 4),
                            Text(
                              'Ứng viên này hiện chưa có nhận xét từ các nhà tuyển dụng trước.',
                              textAlign: TextAlign.center,
                              style: TextStyle(
                                fontSize: 12.5,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ],
                        ),
                      )
                    else
                      Flexible(
                        child: ListView.separated(
                          shrinkWrap: true,
                          itemCount: reviews.length + (hasMore ? 1 : 0),
                          separatorBuilder: (_, _) =>
                              const SizedBox(height: 10),
                          itemBuilder: (_, i) {
                            if (i >= reviews.length) {
                              return Center(
                                child: TextButton.icon(
                                  onPressed: isLoadingMore
                                      ? null
                                      : () => loadPage(
                                            page: currentPage + 1,
                                            append: true,
                                          ),
                                  icon: isLoadingMore
                                      ? const SizedBox(
                                          width: 14,
                                          height: 14,
                                          child: CircularProgressIndicator(
                                              strokeWidth: 2),
                                        )
                                      : const Icon(Icons.expand_more_rounded,
                                          size: 18),
                                  label: Text(
                                    isLoadingMore
                                        ? 'Đang tải thêm...'
                                        : 'Xem thêm đánh giá (${reviews.length}/$totalCount)',
                                  ),
                                ),
                              );
                            }
                            final r = reviews[i];
                            final hasComment =
                                r.comment != null && r.comment!.trim().isNotEmpty;
                            return Container(
                              padding: const EdgeInsets.all(14),
                              decoration: BoxDecoration(
                                color: r.isCurrentRecruiter
                                    ? const Color(0xFFE6F0FF)
                                        .withValues(alpha: 0.35)
                                    : Colors.white,
                                borderRadius: BorderRadius.circular(14),
                                border: Border.all(
                                  color: r.isCurrentRecruiter
                                      ? const Color(0xFF93C5FD)
                                      : AppColors.rule,
                                ),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  // Hàng 1: Logo công ty + Tên NTD + Badges + Ngày
                                  Row(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      CircleAvatar(
                                        radius: 17,
                                        backgroundColor: AppColors.navy,
                                        foregroundImage: (r.companyLogoUrl !=
                                                    null &&
                                                r.companyLogoUrl!.isNotEmpty)
                                            ? CachedNetworkImageProvider(
                                                ApiClient.resolveMediaUrl(
                                                    r.companyLogoUrl!),
                                              )
                                            : null,
                                        child: Text(
                                          r.recruiterName.isNotEmpty
                                              ? r.recruiterName[0].toUpperCase()
                                              : 'N',
                                          style: const TextStyle(
                                            fontSize: 13,
                                            fontWeight: FontWeight.w800,
                                            color: Color(0xFFFFD54F),
                                          ),
                                        ),
                                      ),
                                      const SizedBox(width: 10),
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            Wrap(
                                              spacing: 6,
                                              runSpacing: 4,
                                              crossAxisAlignment:
                                                  WrapCrossAlignment.center,
                                              children: [
                                                Text(
                                                  r.recruiterName,
                                                  style: const TextStyle(
                                                    fontSize: 13.5,
                                                    fontWeight: FontWeight.w800,
                                                    color: AppColors.navy,
                                                  ),
                                                ),
                                                if (r.isCompanyVerified)
                                                  Container(
                                                    padding: const EdgeInsets
                                                        .symmetric(
                                                        horizontal: 6,
                                                        vertical: 1.5),
                                                    decoration: BoxDecoration(
                                                      color: const Color(
                                                          0xFFDCFCE7),
                                                      borderRadius:
                                                          BorderRadius.circular(
                                                              999),
                                                    ),
                                                    child: const Text(
                                                      '✓ Đã xác thực',
                                                      style: TextStyle(
                                                        fontSize: 10,
                                                        fontWeight:
                                                            FontWeight.w700,
                                                        color:
                                                            Color(0xFF12793A),
                                                      ),
                                                    ),
                                                  ),
                                                if (r.isCurrentRecruiter)
                                                  Container(
                                                    padding: const EdgeInsets
                                                        .symmetric(
                                                        horizontal: 6,
                                                        vertical: 1.5),
                                                    decoration: BoxDecoration(
                                                      color: const Color(
                                                          0xFFE6F0FF),
                                                      borderRadius:
                                                          BorderRadius.circular(
                                                              999),
                                                    ),
                                                    child: const Text(
                                                      'Đánh giá từ bạn',
                                                      style: TextStyle(
                                                        fontSize: 10,
                                                        fontWeight:
                                                            FontWeight.w700,
                                                        color:
                                                            Color(0xFF1E50DC),
                                                      ),
                                                    ),
                                                  ),
                                              ],
                                            ),
                                            if (r.isCurrentRecruiter &&
                                                r.jobTitle.isNotEmpty) ...[
                                              const SizedBox(height: 3),
                                              Row(
                                                children: [
                                                  const Icon(
                                                    Icons.work_outline_rounded,
                                                    size: 12,
                                                    color:
                                                        AppColors.textSecondary,
                                                  ),
                                                  const SizedBox(width: 4),
                                                  Expanded(
                                                    child: Text(
                                                      r.jobTitle,
                                                      maxLines: 1,
                                                      overflow:
                                                          TextOverflow.ellipsis,
                                                      style: const TextStyle(
                                                        fontSize: 11.5,
                                                        color: AppColors
                                                            .textSecondary,
                                                      ),
                                                    ),
                                                  ),
                                                ],
                                              ),
                                            ],
                                          ],
                                        ),
                                      ),
                                      const SizedBox(width: 6),
                                      Text(
                                        DateFormatter.formatDate(
                                            r.createdAtUtc),
                                        style: const TextStyle(
                                          fontSize: 11,
                                          color: AppColors.textSecondary,
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 10),
                                  // Hàng 2: 5 sao trực quan + Điểm + Nhãn chất lượng
                                  Row(
                                    children: [
                                      ...List.generate(
                                        5,
                                        (starIdx) => Icon(
                                          starIdx < r.rating
                                              ? Icons.star_rounded
                                              : Icons.star_border_rounded,
                                          size: 17,
                                          color: const Color(0xFFD99B00),
                                        ),
                                      ),
                                      const SizedBox(width: 6),
                                      Text(
                                        '${r.rating}/5',
                                        style: const TextStyle(
                                          fontSize: 12.5,
                                          fontWeight: FontWeight.w800,
                                          color: Color(0xFFB88700),
                                        ),
                                      ),
                                      Text(
                                        ' · ${_starRatingLabel(r.rating)}',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.textSecondary,
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 8),
                                  // Hàng 3: Khung nhận xét tách biệt hoàn toàn
                                  if (hasComment)
                                    Container(
                                      width: double.infinity,
                                      padding: const EdgeInsets.fromLTRB(
                                          12, 9, 12, 9),
                                      decoration: BoxDecoration(
                                        color: AppColors.snow,
                                        borderRadius: BorderRadius.circular(10),
                                        border: const Border(
                                          left: BorderSide(
                                            color: Color(0xFF5B34C9),
                                            width: 3.5,
                                          ),
                                        ),
                                      ),
                                      child: Text(
                                        '“${r.comment!.trim()}”',
                                        style: const TextStyle(
                                          fontSize: 13,
                                          height: 1.4,
                                          fontStyle: FontStyle.italic,
                                          color: AppColors.navy,
                                        ),
                                      ),
                                    )
                                  else
                                    const Text(
                                      '(Nhà tuyển dụng không để lại nhận xét chi tiết)',
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontStyle: FontStyle.italic,
                                        color: AppColors.textMuted,
                                      ),
                                    ),
                                ],
                              ),
                            );
                          },
                        ),
                      ),
                  ],
                ),
              ),
            ),
          );
        },
      ),
    );
  }

  Future<void> _openWorkExperienceEvidence(
    CandidateWorkExperienceDto exp,
    WorkExperienceEvidenceDto ev,
  ) async {
    if (_loadingEvidenceIds.contains(ev.id)) return;
    final rec = context.read<RecruiterProvider>();
    String? url = _evidenceUrlCache[ev.id];
    if (url == null || url.isEmpty) {
      setState(() => _loadingEvidenceIds.add(ev.id));
      url = await rec.fetchWorkExperienceEvidenceAccessUrl(
        widget.jobId,
        _activeApplicationId,
        exp.id,
        ev.id,
      );
      if (!mounted) return;
      setState(() => _loadingEvidenceIds.remove(ev.id));
      if (url != null && url.isNotEmpty) {
        _evidenceUrlCache[ev.id] = url;
      }
    }
    if (url == null || url.isEmpty) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            rec.errorMessage ?? 'Không thể mở minh chứng kinh nghiệm lúc này.',
          ),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    if (!ev.isImage) {
      await _openExternalUrl(url);
      return;
    }

    if (!mounted) return;
    final resolvedUrl = _resolvePublicUrl(url);
    await showDialog<void>(
      context: context,
      builder: (ctx) => Dialog(
        insetPadding: const EdgeInsets.all(14),
        backgroundColor: Colors.black,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
        clipBehavior: Clip.antiAlias,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Container(
              color: Colors.black87,
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
              child: Row(
                children: [
                  Expanded(
                    child: Text(
                      ev.originalFileName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        color: Colors.white,
                        fontSize: 13.5,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                  IconButton(
                    tooltip: 'Mở trong trình duyệt',
                    onPressed: () => _openExternalUrl(resolvedUrl),
                    icon: const Icon(Icons.open_in_new_rounded,
                        color: Colors.white, size: 19),
                  ),
                  IconButton(
                    tooltip: 'Đóng',
                    onPressed: () => Navigator.pop(ctx),
                    icon: const Icon(Icons.close_rounded,
                        color: Colors.white, size: 22),
                  ),
                ],
              ),
            ),
            ConstrainedBox(
              constraints: BoxConstraints(
                maxHeight: MediaQuery.sizeOf(ctx).height * 0.72,
              ),
              child: InteractiveViewer(
                minScale: 0.8,
                maxScale: 4.0,
                child: CachedNetworkImage(
                  imageUrl: resolvedUrl,
                  fit: BoxFit.contain,
                  placeholder: (_, _) => const SizedBox(
                    height: 240,
                    child: Center(
                      child: CircularProgressIndicator(color: Colors.white),
                    ),
                  ),
                  errorWidget: (_, _, _) => const SizedBox(
                    height: 200,
                    child: Center(
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Icon(Icons.broken_image_outlined,
                              color: Colors.white70, size: 42),
                          SizedBox(height: 8),
                          Text(
                            'Không thể hiển thị ảnh minh chứng',
                            style: TextStyle(color: Colors.white70),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Future<void> _handleReEvaluateAi() async {
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.reEvaluateCandidateAi(
      widget.jobId,
      _activeApplicationId,
    );
    if (!mounted) return;
    if (!ok) {
      _showResultSnack(false, '');
      return;
    }
    final status =
        (rec.selectedCandidate?.aiScreeningStatus ?? '').trim().toUpperCase();
    _syncAiPolling(status);
    if (status == 'COMPLETED' || status == '2') {
      _showResultSnack(
        true,
        'AI đã phân tích lại hồ sơ, sau khi đã che thông tin cá nhân của ứng viên.',
      );
    } else if (_isAiInProgress(status)) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Đã gửi yêu cầu chấm lại AI. Hệ thống đang phân tích và sẽ tự cập nhật...',
          ),
          backgroundColor: AppColors.primary,
        ),
      );
    } else if (status == 'FAILED' || status == '3') {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'AI tạm thời gián đoạn khi chấm lại. Vui lòng thử lại sau ít phút.',
          ),
          backgroundColor: AppColors.warning,
        ),
      );
    } else {
      _showResultSnack(true, 'Đã cập nhật kết quả đánh giá AI.');
    }
  }

  Future<void> _showRejectDialog() async {
    final reasonController = TextEditingController();
    final submittedReason = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Từ chối ứng viên'),
        content: TextField(
          controller: reasonController,
          decoration: const InputDecoration(
            labelText: 'Lý do từ chối (không bắt buộc)',
            hintText: 'vd: Đã đủ nhân sự cho ca làm này',
          ),
          maxLines: 3,
          maxLength: 500,
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(ctx, reasonController.text.trim()),
            child: const Text('Xác nhận từ chối'),
          ),
        ],
      ),
    );
    reasonController.dispose();
    if (submittedReason == null || !mounted) return;
    final ok = await context.read<RecruiterProvider>().rejectCandidate(
          widget.jobId,
          _activeApplicationId,
          submittedReason,
        );
    if (ok) await _refreshSiblingsIfNeeded();
    _showResultSnack(ok, 'Đã từ chối ứng viên.');
  }

  Future<void> _showNoShowDialog({bool isProject = false}) async {
    final reasonController = TextEditingController();
    String? errorText;
    final presets = isProject
        ? const [
            'Quá hạn không bàn giao sản phẩm',
            'Mất liên lạc trong quá trình thực hiện',
            'Tự ý hủy ngang dự án đã nhận',
          ]
        : const [
            'Không đến nhận ca như đã chốt',
            'Không liên lạc được qua điện thoại',
            'Đến muộn quá thời gian quy định',
          ];
    final submittedReason = await showDialog<String>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: Text(
            isProject ? 'Báo không bàn giao dự án' : 'Báo cáo vắng mặt',
          ),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Wrap(
                  spacing: 6,
                  runSpacing: 6,
                  children: presets.map((preset) {
                    final selected = reasonController.text.trim() == preset;
                    return ActionChip(
                      label: Text(
                        preset,
                        style: TextStyle(
                          fontSize: 11,
                          color: selected ? AppColors.error : AppColors.navy,
                        ),
                      ),
                      backgroundColor: selected
                          ? AppColors.error.withValues(alpha: 0.1)
                          : AppColors.snow,
                      side: BorderSide(
                        color: selected ? AppColors.error : AppColors.rule,
                      ),
                      onPressed: () {
                        setDialogState(() {
                          reasonController.text = preset;
                          errorText = null;
                        });
                      },
                    );
                  }).toList(),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: reasonController,
                  decoration: InputDecoration(
                    labelText: 'Chi tiết sự cố (tối thiểu 5 ký tự)',
                    hintText: isProject
                        ? 'VD: Quá hạn nhưng ứng viên chưa bàn giao sản phẩm...'
                        : 'VD: Ứng viên không đến làm đúng ca đã nhận...',
                    errorText: errorText,
                  ),
                  maxLines: 3,
                  maxLength: 500,
                  onChanged: (_) {
                    if (errorText != null) {
                      setDialogState(() => errorText = null);
                    }
                  },
                ),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
              onPressed: () {
                final trimmed = reasonController.text.trim();
                if (trimmed.length < 5) {
                  setDialogState(
                    () => errorText =
                        'Vui lòng nhập chi tiết sự cố tối thiểu 5 ký tự.',
                  );
                  return;
                }
                if (trimmed.length > 500) {
                  setDialogState(
                    () => errorText = 'Chi tiết sự cố tối đa 500 ký tự.',
                  );
                  return;
                }
                Navigator.pop(ctx, trimmed);
              },
              child: Text(
                isProject ? 'Xác nhận không bàn giao' : 'Gửi báo cáo',
              ),
            ),
          ],
        ),
      ),
    );
    reasonController.dispose();
    if (submittedReason == null || !mounted) return;
    final ok = await context.read<RecruiterProvider>().reportCandidateNoShow(
          widget.jobId,
          _activeApplicationId,
          submittedReason,
        );
    if (ok) await _refreshSiblingsIfNeeded();
    _showResultSnack(
      ok,
      isProject
          ? 'Đã ghi nhận báo cáo không bàn giao dự án.'
          : 'Đã ghi nhận báo cáo vắng mặt.',
    );
  }

  Future<void> _showReviewDialog() async {
    int rating = 5;
    final commentController = TextEditingController();
    bool submitting = false;
    String? inlineError;
    final submittedOk = await showDialog<bool>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Đánh giá ứng viên'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Row(
                  mainAxisAlignment: MainAxisAlignment.center,
                  children: List.generate(5, (i) {
                    final star = i + 1;
                    return IconButton(
                      icon: Icon(
                        star <= rating
                            ? Icons.star_rounded
                            : Icons.star_border_rounded,
                        color: AppColors.sunDeep,
                        size: 32,
                      ),
                      onPressed: submitting
                          ? null
                          : () => setDialogState(() => rating = star),
                    );
                  }),
                ),
                Text(
                  '$rating/5 sao — ${_starRatingLabel(rating)}',
                  style: const TextStyle(
                    fontSize: 13,
                    fontWeight: FontWeight.w700,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 10),
                if (inlineError != null) ...[
                  Container(
                    width: double.infinity,
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: AppColors.errorLight,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      inlineError!,
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                        color: AppColors.error,
                      ),
                    ),
                  ),
                ],
                TextField(
                  controller: commentController,
                  enabled: !submitting,
                  decoration: const InputDecoration(
                    labelText: 'Nhận xét thái độ & hiệu quả làm việc',
                    hintText: 'Tối đa 1000 ký tự (không bắt buộc)...',
                  ),
                  maxLines: 3,
                  maxLength: 1000,
                  onChanged: (_) {
                    if (inlineError != null) {
                      setDialogState(() => inlineError = null);
                    }
                  },
                ),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: submitting ? null : () => Navigator.pop(ctx, false),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: submitting
                  ? null
                  : () async {
                      final trimmed = commentController.text.trim();
                      if (trimmed.length > 1000) {
                        setDialogState(
                          () => inlineError =
                              'Nhận xét không được vượt quá 1000 ký tự.',
                        );
                        return;
                      }
                      setDialogState(() {
                        submitting = true;
                        inlineError = null;
                      });
                      final rec = context.read<RecruiterProvider>();
                      final ok = await rec.submitCandidateReview(
                        jobId: widget.jobId,
                        applicationId: _activeApplicationId,
                        rating: rating,
                        comment: trimmed,
                      );
                      if (!ctx.mounted) return;
                      if (ok) {
                        Navigator.pop(ctx, true);
                      } else {
                        setDialogState(() {
                          submitting = false;
                          inlineError = rec.errorMessage ??
                              'Không thể gửi đánh giá. Vui lòng thử lại.';
                        });
                      }
                    },
              child: Text(submitting ? 'Đang gửi...' : 'Gửi đánh giá'),
            ),
          ],
        ),
      ),
    );
    commentController.dispose();
    if (submittedOk == true && mounted) {
      await _refreshSiblingsIfNeeded();
      _showResultSnack(true, 'Đã gửi đánh giá ứng viên thành công!');
    }
  }

  Future<void> _confirmAndSendOffer(RecruiterCandidateDetailDto c) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận gửi lời mời?'),
        content: Text(
          c.isProjectDeadline
              ? 'Hệ thống sẽ giữ 1 chỉ tiêu và gửi lời mời nhận dự án cho ${c.fullName}.'
              : c.isRecurringParttime
                  ? 'Hệ thống sẽ tạm giữ 1 vị trí và gửi lời mời tham gia nhóm ca cho ${c.fullName}.'
                  : 'Hệ thống sẽ tạm giữ 1 chỗ trong ca làm và gửi lời mời cho ${c.fullName}.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận gửi'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.sendCandidateOffer(widget.jobId, _activeApplicationId);
    if (ok) {
      await _refreshSiblingsIfNeeded();
    }
    _showResultSnack(ok, 'Đã gửi lời mời tới ứng viên!');
  }

  Future<void> _confirmAndComplete(RecruiterCandidateDetailDto c) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(
          c.isProjectDeadline
              ? 'Nghiệm thu & Hoàn thành dự án?'
              : 'Xác nhận hoàn thành công việc?',
        ),
        content: Text(
          c.isReviewEligible
              ? 'Xác nhận ${c.fullName} đã hoàn thành công việc? Sau khi xác nhận, bạn có thể đánh giá sao trong vòng 14 ngày.'
              : 'Xác nhận ${c.fullName} đã hoàn thành ca làm việc? Số ca hoàn thành sẽ được cộng vào hồ sơ uy tín (đánh giá sao chỉ áp dụng cho công việc Dự án / Freelance / Online).',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận hoàn thành'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.confirmCandidateCompletion(
      widget.jobId,
      _activeApplicationId,
    );
    if (ok) {
      await _refreshSiblingsIfNeeded();
    }
    _showResultSnack(
      ok,
      c.isProjectDeadline
          ? 'Đã nghiệm thu & hoàn thành dự án!'
          : 'Đã xác nhận ứng viên hoàn thành!',
    );
  }

  void _showResultSnack(bool ok, String successMsg) {
    if (!mounted) return;
    final err = context.read<RecruiterProvider>().errorMessage;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(ok ? successMsg : (err ?? 'Thao tác thất bại.')),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  String _resolvePublicUrl(String rawUrl) {
    final trimmed = rawUrl.trim();
    if (trimmed.startsWith('http://') || trimmed.startsWith('https://')) {
      return trimmed;
    }
    final baseUri = Uri.tryParse(ApiClient().dio.options.baseUrl);
    if (baseUri != null && baseUri.hasAuthority) {
      final path = trimmed.startsWith('/') ? trimmed : '/$trimmed';
      return '${baseUri.scheme}://${baseUri.authority}$path';
    }
    return trimmed;
  }

  Future<void> _openExternalUrl(String rawUrl) async {
    final resolved = _resolvePublicUrl(rawUrl);
    final uri = Uri.tryParse(resolved);
    if (uri == null || !(uri.scheme == 'http' || uri.scheme == 'https')) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đường dẫn tệp không hợp lệ.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    final launched = await ExternalUrlOpener.open(resolved);
    if (!launched && mounted) {
      await Clipboard.setData(ClipboardData(text: resolved));
      if (!mounted) return;
      showDialog(
        context: context,
        builder: (ctx) => AlertDialog(
          title: const Text('Đường dẫn tài liệu'),
          content: SelectableText(
            resolved,
            style: const TextStyle(fontSize: 13),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Đóng'),
            ),
          ],
        ),
      );
    }
  }

  void _showPortfolioSheet(List<CandidatePortfolioItemDto> items) {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => SafeArea(
        child: DraggableScrollableSheet(
          expand: false,
          initialChildSize: 0.72,
          maxChildSize: 0.92,
          minChildSize: 0.4,
          builder: (_, scrollController) => Padding(
            padding: const EdgeInsets.fromLTRB(18, 12, 18, 18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Center(
                  child: Container(
                    width: 40,
                    height: 4,
                    decoration: BoxDecoration(
                      color: AppColors.rule,
                      borderRadius: BorderRadius.circular(2),
                    ),
                  ),
                ),
                const SizedBox(height: 12),
                Row(
                  children: [
                    const Icon(Icons.collections_bookmark_outlined,
                        color: AppColors.primary),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        'Portfolio & Minh chứng (${items.length})',
                        style: const TextStyle(
                          fontSize: 16.5,
                          fontWeight: FontWeight.w800,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: () => Navigator.pop(ctx),
                      icon: const Icon(Icons.close_rounded),
                    ),
                  ],
                ),
                const Divider(height: 16),
                Expanded(
                  child: ListView.separated(
                    controller: scrollController,
                    itemCount: items.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 12),
                    itemBuilder: (_, index) {
                      final item = items[index];
                      final resolvedUrl = _resolvePublicUrl(item.mediaUrl);
                      final hostLabel = Uri.tryParse(resolvedUrl)
                              ?.host
                              .replaceFirst('www.', '') ??
                          'Liên kết ngoài';
                      return InkWell(
                        onTap: () => _openExternalUrl(item.mediaUrl),
                        borderRadius: BorderRadius.circular(14),
                        child: Container(
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(color: AppColors.rule),
                          ),
                          clipBehavior: Clip.antiAlias,
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              if (item.mediaType == 'IMAGE')
                                CachedNetworkImage(
                                  imageUrl: resolvedUrl,
                                  height: 180,
                                  width: double.infinity,
                                  fit: BoxFit.cover,
                                  errorWidget: (_, _, _) => Container(
                                    height: 90,
                                    color: AppColors.mist,
                                    child: const Center(
                                      child: Icon(Icons.broken_image_outlined,
                                          color: AppColors.textMuted),
                                    ),
                                  ),
                                )
                              else
                                Container(
                                  height: 90,
                                  width: double.infinity,
                                  color: item.mediaType == 'VIDEO'
                                      ? AppColors.navy
                                      : AppColors.sky,
                                  child: Row(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    children: [
                                      Icon(
                                        item.mediaType == 'VIDEO'
                                            ? Icons.play_circle_fill_rounded
                                            : Icons.open_in_new_rounded,
                                        color: item.mediaType == 'VIDEO'
                                            ? Colors.white
                                            : AppColors.primary,
                                        size: 32,
                                      ),
                                      const SizedBox(width: 10),
                                      Text(
                                        item.mediaType == 'VIDEO'
                                            ? 'Mở video minh chứng'
                                            : hostLabel,
                                        style: TextStyle(
                                          fontWeight: FontWeight.w700,
                                          color: item.mediaType == 'VIDEO'
                                              ? Colors.white
                                              : AppColors.primary,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                              Padding(
                                padding: const EdgeInsets.all(12),
                                child: Row(
                                  children: [
                                    Expanded(
                                      child: Text(
                                        (item.caption?.trim().isNotEmpty ??
                                                false)
                                            ? item.caption!
                                            : 'Minh chứng #${index + 1} (${item.mediaType.toUpperCase() == 'IMAGE' ? 'Hình ảnh' : item.mediaType.toUpperCase() == 'VIDEO' ? 'Video' : 'Liên kết'})',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.textPrimary,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    const Icon(Icons.open_in_new_rounded,
                                        size: 16, color: AppColors.primary),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  // ==================== TAB 1: TỔNG QUAN (ĐỒNG BỘ WEBSITE) ====================
  Widget _buildOverviewTab(
    RecruiterProvider rec,
    RecruiterCandidateDetailDto c,
  ) {
    final isContactUnlocked = c.status == 'CONFIRMED' ||
        c.status == 'COMPLETED' ||
        c.status == 'NO_SHOW';
    final isPending = c.status == 'PENDING';
    final isOffered = c.status == 'OFFERED';
    final requiredCriteriaLabel =
        requiredCriteriaResultLabel(c.aiScreeningRecommendation);
    final notSuitable = c.aiScreeningRecommendation == aiRequiredCriteriaNotMet;
    final genderVi = formatGenderVi(c.gender);
    final dobVi = (c.dateOfBirth != null && c.dateOfBirth!.isNotEmpty)
        ? DateFormatter.formatDate(c.dateOfBirth)
        : null;
    final genderDobText = [
      genderVi ?? 'Chưa rõ',
      if (dobVi != null && dobVi.isNotEmpty) dobVi,
    ].join(' · ');

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 24),
      children: [
        ResponsiveContainer(
          maxWidth: 880,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (requiredCriteriaLabel != null) ...[
                Align(
                  alignment: Alignment.centerLeft,
                  child: _miniBadge(
                    requiredCriteriaLabel,
                    notSuitable
                        ? RecruiterPalette.dangerSoft
                        : RecruiterPalette.warningSoft,
                    notSuitable
                        ? RecruiterPalette.danger
                        : RecruiterPalette.warning,
                  ),
                ),
                const SizedBox(height: 12),
              ],
              // Bộ chuyển ca có bảng màu trạng thái chuẩn Web
              if (!c.isProjectDeadline && _siblings.length > 1) ...[
                Container(
                  margin: const EdgeInsets.only(bottom: 12),
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: AppColors.sky.withValues(alpha: 0.45),
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: AppColors.rule),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Các ca đã nộp (${_siblings.length})',
                        style: const TextStyle(
                          fontSize: 12.5,
                          fontWeight: FontWeight.w700,
                          color: AppColors.primary,
                        ),
                      ),
                      const SizedBox(height: 8),
                      Wrap(
                        spacing: 8,
                        runSpacing: 7,
                        children: _siblings.map((sib) {
                          final selected =
                              sib.applicationId == _activeApplicationId;
                          final st = candidateStatusStyle(
                            sib.status,
                            jobType: sib.jobType,
                          );
                          return InkWell(
                            borderRadius: BorderRadius.circular(999),
                            onTap: () => _switchApplication(sib.applicationId),
                            child: Container(
                              padding: const EdgeInsets.fromLTRB(10, 6, 7, 6),
                              decoration: BoxDecoration(
                                color: selected
                                    ? RecruiterPalette.brand
                                    : Colors.white,
                                borderRadius: BorderRadius.circular(999),
                                border: Border.all(
                                  color: selected
                                      ? RecruiterPalette.brand
                                      : st.border,
                                  width: selected ? 1.5 : 1,
                                ),
                              ),
                              child: Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  if (selected) ...[
                                    const Icon(Icons.check_rounded,
                                        size: 14, color: Colors.white),
                                    const SizedBox(width: 4),
                                  ],
                                  Text(
                                    formatShortShiftLabel(
                                      jobType: sib.jobType,
                                      workDate: sib.workDate,
                                      startTime: sib.startTime,
                                      endTime: sib.endTime,
                                      recurringShiftName:
                                          sib.recurringShiftName,
                                      deadline: sib.deadline,
                                    ),
                                    style: TextStyle(
                                      fontSize: 12,
                                      fontWeight: selected
                                          ? FontWeight.w700
                                          : FontWeight.w600,
                                      color: selected
                                          ? Colors.white
                                          : AppColors.navy,
                                    ),
                                  ),
                                  const SizedBox(width: 6),
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 7, vertical: 2),
                                    decoration: BoxDecoration(
                                      color: selected
                                          ? Colors.white.withValues(alpha: 0.22)
                                          : st.bg,
                                      borderRadius: BorderRadius.circular(999),
                                    ),
                                    child: Text(
                                      shortCandidateStatusLabel(sib.status),
                                      style: TextStyle(
                                        fontSize: 10.5,
                                        fontWeight: FontWeight.w700,
                                        color: selected ? Colors.white : st.fg,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          );
                        }).toList(),
                      ),
                    ],
                  ),
                ),
              ],
              // 1. Thẻ tổng quan ứng viên + Ca ứng tuyển
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          CircleAvatar(
                            radius: 26,
                            backgroundColor: const Color(0xFFFFF3C4),
                            foregroundImage: (c.avatarUrl != null &&
                                    c.avatarUrl!.isNotEmpty)
                                ? CachedNetworkImageProvider(
                                    ApiClient.resolveMediaUrl(c.avatarUrl!),
                                  )
                                : null,
                            onForegroundImageError:
                                (c.avatarUrl != null && c.avatarUrl!.isNotEmpty)
                                    ? (_, _) {}
                                    : null,
                            child: Text(
                              c.fullName.isNotEmpty
                                  ? c.fullName[0].toUpperCase()
                                  : 'U',
                              style: const TextStyle(
                                fontSize: 20,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  c.fullName,
                                  style: const TextStyle(
                                    fontSize: 17,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 2),
                                Text(
                                  c.jobTitle,
                                  maxLines: 2,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                if (c.appliedAtUtc.isNotEmpty) ...[
                                  const SizedBox(height: 2),
                                  Text(
                                    'Nộp ngày ${DateFormatter.formatDate(c.appliedAtUtc)}',
                                    style: const TextStyle(
                                      fontSize: 11.5,
                                      color: AppColors.textMuted,
                                    ),
                                  ),
                                ],
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          StatusBadge(status: c.status, jobType: c.jobType),
                        ],
                      ),
                      if (c.isProjectDeadline ||
                          c.isRecurringParttime ||
                          (c.workDate != null && c.workDate!.isNotEmpty)) ...[
                        const Divider(height: 20),
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(11),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(12),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                c.isProjectDeadline
                                    ? 'Dự án / Freelance: ${formatShortShiftLabel(jobType: c.jobType, deadline: c.deadline)}'
                                    : c.isRecurringParttime
                                        ? 'Part-time định kỳ: ${formatShortShiftLabel(jobType: c.jobType, recurringShiftName: c.recurringShiftName, startTime: c.startTime, endTime: c.endTime)}'
                                        : 'Ca ứng tuyển: ${DateFormatter.formatDate(c.workDate)} (${DateFormatter.formatShiftDuration(c.startTime, c.endTime)})',
                                style: const TextStyle(
                                  fontSize: 13,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.primary,
                                ),
                              ),
                              if (c.isRecurringParttime &&
                                  ((c.recurringDaysOfWeek != null &&
                                          c.recurringDaysOfWeek!.isNotEmpty) ||
                                      (c.recurringStartDate != null &&
                                          c.recurringStartDate!.isNotEmpty))) ...[
                                const SizedBox(height: 4),
                                Text(
                                  [
                                    if (c.recurringDaysOfWeek != null &&
                                        c.recurringDaysOfWeek!.isNotEmpty)
                                      formatDaysOfWeekVi(c.recurringDaysOfWeek),
                                    if (c.recurringStartDate != null &&
                                        c.recurringStartDate!.isNotEmpty)
                                      '${DateFormatter.formatDate(c.recurringStartDate)} → ${DateFormatter.formatDate(c.recurringEndDate)}',
                                  ].where((s) => s.isNotEmpty).join(' • '),
                                  style: const TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                              if (c.shiftVacancies > 0) ...[
                                const SizedBox(height: 5),
                                Wrap(
                                  spacing: 8,
                                  runSpacing: 4,
                                  children: [
                                    Text(
                                      'Chỉ tiêu ca: ${c.shiftConfirmedCount}/${c.shiftVacancies} đã chốt',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                        color: AppColors.navy,
                                      ),
                                    ),
                                    if (c.shiftActiveOfferedCount > 0)
                                      Text(
                                        '• ${c.shiftActiveOfferedCount} đang chờ phản hồi lời mời',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: Color(0xFF8A6A00),
                                        ),
                                      ),
                                  ],
                                ),
                              ],
                            ],
                          ),
                        ),
                      ],
                      if (isOffered &&
                          c.offerExpiresAtUtc != null &&
                          c.offerExpiresAtUtc!.isNotEmpty) ...[
                        const SizedBox(height: 8),
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 8),
                          decoration: BoxDecoration(
                            color: const Color(0xFFFFF3C4),
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: Row(
                            children: [
                              const Icon(Icons.timer_outlined,
                                  size: 16, color: Color(0xFF8A6A00)),
                              const SizedBox(width: 8),
                              Expanded(
                                child: Text(
                                  'Hạn phản hồi lời mời: ${DateFormatter.formatDateTime(c.offerExpiresAtUtc)}',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: Color(0xFF8A6A00),
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                      // Chỉ hiển thị khung Lý do khi trạng thái có lý do thực sự (không hiện khi PENDING)
                      if (_shouldShowStatusReasonBanner(c)) ...[
                        const SizedBox(height: 8),
                        Builder(
                          builder: (_) {
                            final isPositive = c.status == 'CONFIRMED' ||
                                c.status == 'COMPLETED';
                            final st = candidateStatusStyle(c.status,
                                jobType: c.jobType);
                            final reasonText = formatApplicationStatusReasonVi(
                                c.statusReason)!;
                            return Container(
                              width: double.infinity,
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 10, vertical: 8),
                              decoration: BoxDecoration(
                                color: st.bg,
                                borderRadius: BorderRadius.circular(10),
                              ),
                              child: Text(
                                isPositive
                                    ? reasonText
                                    : 'Lý do: $reasonText',
                                style: TextStyle(
                                  fontSize: 12.5,
                                  fontWeight: FontWeight.w600,
                                  color: st.fg,
                                ),
                              ),
                            );
                          },
                        ),
                      ],
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 12),
              // 2. Tài liệu ứng tuyển ngay phía trên (mở nhanh CV & Portfolio không cần cuộn)
              _buildDocumentsCard(rec, c, useTestKeys: true),
              const SizedBox(height: 12),
              // 3. Thông tin cá nhân & Chỉ số uy tín (đồng bộ Website)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Thông tin cá nhân & Chỉ số uy tín',
                        style: TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                      const SizedBox(height: 10),
                      // 4 ô thông tin cá nhân (Email & Địa chỉ full-width để không bẻ chữ)
                      _profileTile(
                        label: 'EMAIL LIÊN HỆ',
                        value: isContactUnlocked
                            ? (c.email?.isNotEmpty == true
                                ? c.email!
                                : 'Chưa cập nhật')
                            : '🔒 Chưa mở',
                        muted: !isContactUnlocked,
                      ),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Expanded(
                            child: _profileTile(
                              label: 'SỐ ĐIỆN THOẠI',
                              value: isContactUnlocked
                                  ? (c.phoneNumber?.isNotEmpty == true
                                      ? c.phoneNumber!
                                      : 'Chưa cập nhật')
                                  : '🔒 Chưa mở',
                              muted: !isContactUnlocked,
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: _profileTile(
                              label: 'GIỚI TÍNH & NGÀY SINH',
                              value: genderDobText,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      _profileTile(
                        label: 'ĐỊA CHỈ HIỆN TẠI',
                        value: c.address?.trim().isNotEmpty == true
                            ? c.address!.trim()
                            : 'Chưa cập nhật',
                      ),
                      if (!isContactUnlocked) ...[
                        const SizedBox(height: 8),
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 8),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(10),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Icon(
                                isOffered
                                    ? Icons.hourglass_top_rounded
                                    : Icons.lock_outline_rounded,
                                size: 15,
                                color: AppColors.textSecondary,
                              ),
                              const SizedBox(width: 7),
                              Expanded(
                                child: Text(
                                  isPending
                                      ? 'Số điện thoại & Email sẽ mở tự động sau khi bạn gửi lời mời và ứng viên xác nhận nhận việc.'
                                      : isOffered
                                          ? 'Đang chờ ứng viên xác nhận nhận việc để tự động hiển thị Số điện thoại & Email.'
                                          : 'Thông tin liên hệ được ẩn do đơn không ở trạng thái xác nhận nhận việc.',
                                  style: const TextStyle(
                                    fontSize: 11.8,
                                    height: 1.35,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                      const SizedBox(height: 12),
                      // 3 Thẻ chỉ số uy tín giống Website (Vàng / Xanh lá / Hồng đỏ)
                      IntrinsicHeight(
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                          Expanded(
                            child: Container(
                              padding: const EdgeInsets.all(10),
                              decoration: BoxDecoration(
                                color: const Color(0xFFECFDF5),
                                borderRadius: BorderRadius.circular(12),
                                border:
                                    Border.all(color: const Color(0xFFA7F3D0)),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Text(
                                    'Hoàn thành',
                                    style: TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                      color: Color(0xFF065F46),
                                    ),
                                  ),
                                  const SizedBox(height: 4),
                                  Text(
                                    '${c.completedShiftsCount}',
                                    style: const TextStyle(
                                      fontSize: 18,
                                      fontWeight: FontWeight.w900,
                                      color: Color(0xFF12793A),
                                    ),
                                  ),
                                  const Text(
                                    'việc',
                                    style: TextStyle(
                                      fontSize: 11,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Container(
                              padding: const EdgeInsets.all(10),
                              decoration: BoxDecoration(
                                color: const Color(0xFFFFF1F2),
                                borderRadius: BorderRadius.circular(12),
                                border:
                                    Border.all(color: const Color(0xFFFECDD3)),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Text(
                                    'Vắng mặt (12t)',
                                    style: TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                      color: Color(0xFF9F1239),
                                    ),
                                  ),
                                  const SizedBox(height: 4),
                                  Text(
                                    '${c.noShowCount}',
                                    style: const TextStyle(
                                      fontSize: 18,
                                      fontWeight: FontWeight.w900,
                                      color: Color(0xFFB4235A),
                                    ),
                                  ),
                                  const Text(
                                    'lần',
                                    style: TextStyle(
                                      fontSize: 11,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Container(
                              padding: const EdgeInsets.all(10),
                              decoration: BoxDecoration(
                                color: const Color(0xFFFFFBEB),
                                borderRadius: BorderRadius.circular(12),
                                border:
                                    Border.all(color: const Color(0xFFFDE68A)),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Text(
                                    'Đánh giá sao',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                      color: Color(0xFF92400E),
                                    ),
                                  ),
                                  const Text(
                                    'Dự án / Online',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(
                                      fontSize: 9.5,
                                      color: Color(0xFFB45309),
                                    ),
                                  ),
                                  const SizedBox(height: 4),
                                  Text(
                                    '★ ${c.averageRating != null ? c.averageRating!.toStringAsFixed(1) : '—'}',
                                    style: const TextStyle(
                                      fontSize: 18,
                                      fontWeight: FontWeight.w900,
                                      color: Color(0xFFB88700),
                                    ),
                                  ),
                                  Text(
                                    '(${c.totalReviewsCount} lượt)',
                                    style: const TextStyle(
                                      fontSize: 11,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                  if (c.totalReviewsCount > 0) ...[
                                    const SizedBox(height: 6),
                                    InkWell(
                                      onTap: () => _showHistoricalReviewsSheet(c),
                                      borderRadius: BorderRadius.circular(6),
                                      child: const FittedBox(
                                        fit: BoxFit.scaleDown,
                                        alignment: Alignment.centerLeft,
                                        child: Text(
                                          'Xem nhận xét →',
                                          maxLines: 1,
                                          softWrap: false,
                                          style: TextStyle(
                                            fontSize: 11.5,
                                            fontWeight: FontWeight.w800,
                                            color: RecruiterPalette.brand,
                                          ),
                                        ),
                                      ),
                                    ),
                                  ],
                                ],
                              ),
                            ),
                          ),
                        ],
                        ),
                      ),
                      if (c.selfIntroduction != null &&
                          c.selfIntroduction!.trim().isNotEmpty) ...[
                        const SizedBox(height: 12),
                        const Text(
                          'GIỚI THIỆU BẢN THÂN',
                          style: TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w700,
                            letterSpacing: 0.4,
                            color: AppColors.textSecondary,
                          ),
                        ),
                        const SizedBox(height: 6),
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(12),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: Text(
                            c.selfIntroduction!.trim(),
                            style: const TextStyle(
                              fontSize: 13,
                              height: 1.45,
                              color: AppColors.navy,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
              // 4. Đánh giá bạn đã gửi (nếu đã COMPLETED & đã review)
              if (c.status == 'COMPLETED' && c.hasReview) ...[
                const SizedBox(height: 12),
                _buildMySubmittedReviewCard(c),
              ],
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildDocumentsCard(
    RecruiterProvider rec,
    RecruiterCandidateDetailDto c, {
    bool useTestKeys = false,
  }) {
    final hasCv =
        c.cvSnapshotUrl != null && c.cvSnapshotUrl!.trim().isNotEmpty;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Hồ sơ đính kèm (CV & Portfolio)',
              style: TextStyle(
                fontSize: 14.5,
                fontWeight: FontWeight.w800,
                color: AppColors.navy,
              ),
            ),
            const SizedBox(height: 10),
            Wrap(
              spacing: 10,
              runSpacing: 10,
              children: [
                FilledButton.icon(
                  key: useTestKeys ? const Key('view_cv_pdf_button') : null,
                  onPressed:
                      (!_loadingCv && hasCv) ? () => _openCvAccess(rec, c) : null,
                  style: FilledButton.styleFrom(
                    backgroundColor: AppColors.error,
                    foregroundColor: Colors.white,
                  ),
                  icon: _loadingCv
                      ? const SizedBox(
                          width: 16,
                          height: 16,
                          child: CircularProgressIndicator(
                            strokeWidth: 2,
                            color: Colors.white,
                          ),
                        )
                      : const Icon(Icons.picture_as_pdf_rounded, size: 18),
                  label: Text(
                    _loadingCv
                        ? 'Đang mở CV...'
                        : hasCv
                            ? 'Xem CV (PDF)'
                            : 'Không kèm CV (PDF)',
                  ),
                ),
                OutlinedButton.icon(
                  key: useTestKeys ? const Key('view_portfolio_button') : null,
                  onPressed: c.portfolioMedia.isNotEmpty
                      ? () => _showPortfolioSheet(c.portfolioMedia)
                      : null,
                  icon: const Icon(Icons.collections_bookmark_outlined,
                      size: 18),
                  label: Text(
                    c.portfolioMedia.isNotEmpty
                        ? 'Xem Portfolio (${c.portfolioMedia.length})'
                        : 'Chưa có Portfolio',
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildMySubmittedReviewCard(RecruiterCandidateDetailDto c) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                const Icon(Icons.star_rounded,
                    color: Color(0xFF5B34C9), size: 20),
                const SizedBox(width: 6),
                const Expanded(
                  child: Text(
                    'Đánh giá bạn đã gửi',
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w800,
                      color: Color(0xFF5B34C9),
                    ),
                  ),
                ),
                if (c.review?.createdAtUtc != null &&
                    c.review!.createdAtUtc!.isNotEmpty)
                  Text(
                    DateFormatter.formatDate(c.review!.createdAtUtc),
                    style: const TextStyle(
                      fontSize: 11.5,
                      color: AppColors.textSecondary,
                    ),
                  ),
              ],
            ),
            if (c.review?.isHidden == true) ...[
              const SizedBox(height: 8),
              Container(
                width: double.infinity,
                padding:
                    const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
                decoration: BoxDecoration(
                  color: AppColors.warningLight,
                  borderRadius: BorderRadius.circular(10),
                ),
                child: const Row(
                  children: [
                    Icon(Icons.visibility_off_outlined,
                        size: 15, color: Color(0xFF92400E)),
                    SizedBox(width: 6),
                    Expanded(
                      child: Text(
                        'Đánh giá này đang bị quản trị viên ẩn khỏi hồ sơ công khai.',
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w600,
                          color: Color(0xFF92400E),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 8),
            if (c.review != null) ...[
              Row(
                children: [
                  ...List.generate(
                    5,
                    (i) => Icon(
                      i < c.review!.rating
                          ? Icons.star_rounded
                          : Icons.star_border_rounded,
                      size: 18,
                      color: const Color(0xFFD99B00),
                    ),
                  ),
                  const SizedBox(width: 6),
                  Text(
                    '${c.review!.rating}/5 · ${_starRatingLabel(c.review!.rating)}',
                    style: const TextStyle(
                      fontSize: 12.5,
                      fontWeight: FontWeight.w700,
                      color: Color(0xFFB88700),
                    ),
                  ),
                ],
              ),
              if (c.review!.comment != null &&
                  c.review!.comment!.trim().isNotEmpty) ...[
                const SizedBox(height: 8),
                Container(
                  width: double.infinity,
                  padding: const EdgeInsets.fromLTRB(12, 9, 12, 9),
                  decoration: BoxDecoration(
                    color: AppColors.snow,
                    borderRadius: BorderRadius.circular(10),
                    border: const Border(
                      left: BorderSide(color: Color(0xFF5B34C9), width: 3.5),
                    ),
                  ),
                  child: Text(
                    '“${c.review!.comment!.trim()}”',
                    style: const TextStyle(
                      fontSize: 13,
                      fontStyle: FontStyle.italic,
                      color: AppColors.navy,
                    ),
                  ),
                ),
              ] else
                const Padding(
                  padding: EdgeInsets.only(top: 6),
                  child: Text(
                    '(Không để lại nhận xét bằng lời)',
                    style: TextStyle(
                      fontSize: 12,
                      fontStyle: FontStyle.italic,
                      color: AppColors.textMuted,
                    ),
                  ),
                ),
            ] else
              const Text(
                'Bạn đã hoàn tất gửi đánh giá cho ứng viên này.',
                style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
              ),
          ],
        ),
      ),
    );
  }

  // ==================== TAB 2: ĐÁNH GIÁ AI (ĐỒNG BỘ WEBSITE) ====================
  Widget _buildAiTab(
    RecruiterProvider rec,
    RecruiterCandidateDetailDto c,
  ) {
    final aiStyle = _aiStatusStyle(c.aiScreeningStatus);
    final aiInProgress = _isAiInProgress(c.aiScreeningStatus);
    final total = c.criteriaEvaluations.length;
    // Tiêu chí nhà tuyển dụng tự xem không được đếm vào đạt / không đạt.
    final scored =
        c.criteriaEvaluations.where((e) => !e.isForRecruiter).toList();
    final matched = scored.where((e) => e.matchStatus == 'MATCH').length;
    final noMatch = scored.where((e) => e.matchStatus == 'NO_MATCH').length;
    final evaluated = scored.where((e) => e.isEvaluated).length;
    final unknown = (evaluated - matched - noMatch).clamp(0, scored.length);
    final upperStatus = c.aiScreeningStatus.trim().toUpperCase();
    final aiNotice = upperStatus == 'NOT_CONSENTED'
        ? 'Ứng viên không dùng AI — Hãy xem hồ sơ trực tiếp.'
        : upperStatus != 'MANUAL_REVIEW'
            ? null
            : c.aiManualReviewReason == 'PERSONAL_DATA_DETECTED'
                ? 'Cần xem thủ công — Hồ sơ còn thông tin cá nhân chưa che được nên không gửi cho AI. Hãy xem hồ sơ trực tiếp.'
                : c.aiManualReviewReason == 'CV_UNAVAILABLE'
                    ? 'Cần xem thủ công — Không mở được CV đã nộp. Hãy xem hồ sơ trực tiếp.'
                    : 'Cần xem thủ công — AI không đọc được CV này. Hãy mở CV để xem.';
    final requiredCriteriaLabel =
        requiredCriteriaResultLabel(c.aiScreeningRecommendation);
    final notSuitable = c.aiScreeningRecommendation == aiRequiredCriteriaNotMet;
    final percentage = requiredCriteriaLabel == null ? c.aiMatchPercentage : null;
    final hasAiEvaluation = total > 0 || percentage != null;

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 24),
      children: [
        ResponsiveContainer(
          maxWidth: 880,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      const Expanded(
                        child: Text(
                          'Đánh giá mức độ phù hợp (AI)',
                          style: TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w800,
                            color: AppColors.navy,
                          ),
                        ),
                      ),
                      if (total > 0 && c.hasAiConsent)
                        TextButton.icon(
                          onPressed:
                              rec.isSubmitting ? null : _handleReEvaluateAi,
                          icon: const Icon(Icons.auto_awesome, size: 16),
                          label: const Text('Phân tích lại'),
                        ),
                    ],
                  ),
                  const SizedBox(height: 6),
                  Container(
                    padding:
                        const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                    decoration: BoxDecoration(
                      color:
                          hasAiEvaluation ? aiStyle.bg : const Color(0xFFEEF2FF),
                      borderRadius: BorderRadius.circular(14),
                    ),
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        if (hasAiEvaluation && aiInProgress) ...[
                          SizedBox(
                            width: 11,
                            height: 11,
                            child: CircularProgressIndicator(
                              strokeWidth: 1.8,
                              color: aiStyle.fg,
                            ),
                          ),
                          const SizedBox(width: 6),
                        ],
                        Text(
                          hasAiEvaluation ? aiStyle.label : 'Tóm tắt tự động',
                          style: TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w700,
                            color: hasAiEvaluation
                                ? aiStyle.fg
                                : const Color(0xFF4338CA),
                          ),
                        ),
                      ],
                    ),
                  ),
                  if (aiNotice != null) ...[
                    const SizedBox(height: 8),
                    Text(
                      aiNotice,
                      style: const TextStyle(
                        fontSize: 12.5,
                        height: 1.4,
                        fontWeight: FontWeight.w700,
                        color: AppColors.navy,
                      ),
                    ),
                  ],
                  const SizedBox(height: 12),
                  if (evaluated > 0 || percentage != null) ...[
                    Container(
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFE6F0FF).withValues(alpha: 0.45),
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(
                            color: RecruiterPalette.brand
                                .withValues(alpha: 0.2)),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Expanded(
                                child: Wrap(
                                  spacing: 6,
                                  runSpacing: 6,
                                  children: [
                                    if (evaluated > 0)
                                      _miniBadge(
                                        '✓ $matched Đạt',
                                        const Color(0xFFDCFCE7),
                                        const Color(0xFF12793A),
                                      ),
                                    if (noMatch > 0)
                                      _miniBadge(
                                        '✕ $noMatch Không đạt',
                                        const Color(0xFFFCE7F3),
                                        const Color(0xFFB4235A),
                                      ),
                                    if (unknown > 0)
                                      _miniBadge(
                                        '? $unknown Chưa rõ',
                                        const Color(0xFFFFF3C4),
                                        const Color(0xFF8A6A00),
                                      ),
                                  ],
                                ),
                              ),
                              if (percentage != null)
                                Text(
                                  '${formatAiMatchPercentage(percentage)} phù hợp',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                            ],
                          ),
                          if (requiredCriteriaLabel != null) ...[
                            const SizedBox(height: 8),
                            Text(
                              notSuitable
                                  ? 'Không phù hợp do chưa đạt tiêu chí bắt buộc'
                                  : 'Cần xác minh tiêu chí bắt buộc',
                              style: TextStyle(
                                fontSize: 12.5,
                                fontWeight: FontWeight.w700,
                                color: notSuitable
                                    ? RecruiterPalette.danger
                                    : RecruiterPalette.warning,
                              ),
                            ),
                          ] else if (percentage != null) ...[
                            const SizedBox(height: 10),
                            ClipRRect(
                              borderRadius: BorderRadius.circular(999),
                              child: LinearProgressIndicator(
                                value: (percentage / 100).clamp(0.0, 1.0),
                                minHeight: 7,
                                backgroundColor: Colors.white,
                                color: RecruiterPalette.brand,
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),
                    const SizedBox(height: 12),
                  ],
                  if (total > 0) ...[
                    // Danh sách tiêu chí với viền trái màu theo kết quả
                    ...c.criteriaEvaluations.map((ev) {
                      final isMatch =
                          !ev.isForRecruiter && ev.matchStatus == 'MATCH';
                      final isNoMatch =
                          !ev.isForRecruiter && ev.matchStatus == 'NO_MATCH';
                      final notScored = ev.isForRecruiter || !ev.isEvaluated;
                      final accent = notScored
                          ? const Color(0xFFCBD5E1)
                          : isMatch
                          ? const Color(0xFF10B981)
                          : isNoMatch
                              ? const Color(0xFFF43F5E)
                              : const Color(0xFFF59E0B);
                      final badgeBg = notScored
                          ? const Color(0xFFF1F5F9)
                          : isMatch
                          ? const Color(0xFFDCFCE7)
                          : isNoMatch
                              ? const Color(0xFFFCE7F3)
                              : const Color(0xFFFFF3C4);
                      final badgeFg = notScored
                          ? const Color(0xFF475569)
                          : isMatch
                          ? const Color(0xFF12793A)
                          : isNoMatch
                              ? const Color(0xFFB4235A)
                              : const Color(0xFF8A6A00);
                      final badgeLabel = ev.isForRecruiter
                          ? 'Bạn tự xem'
                          : !ev.isEvaluated
                              ? 'Chưa chấm'
                              : isMatch
                          ? '✓ Đạt'
                          : isNoMatch
                              ? '✕ Không đạt'
                              : '? Chưa rõ';

                      return Container(
                        margin: const EdgeInsets.only(bottom: 10),
                        decoration: BoxDecoration(
                          color: Colors.white,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: AppColors.rule),
                        ),
                        clipBehavior: Clip.antiAlias,
                        child: Container(
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            border: Border(
                              left: BorderSide(color: accent, width: 4),
                            ),
                          ),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: Wrap(
                                      spacing: 6,
                                      runSpacing: 4,
                                      crossAxisAlignment:
                                          WrapCrossAlignment.center,
                                      children: [
                                        Text(
                                          ev.criterionName,
                                          style: const TextStyle(
                                            fontSize: 13.5,
                                            fontWeight: FontWeight.w800,
                                            color: AppColors.navy,
                                          ),
                                        ),
                                        _miniBadge(
                                          ev.isRequired
                                              ? 'Bắt buộc'
                                              : 'Ưu tiên',
                                          ev.isRequired
                                              ? const Color(0xFFFCE7F3)
                                              : AppColors.snow,
                                          ev.isRequired
                                              ? const Color(0xFFB4235A)
                                              : AppColors.textSecondary,
                                        ),
                                        if (ev.isBySystem)
                                          _miniBadge(
                                            'Hệ thống xét',
                                            AppColors.snow,
                                            AppColors.textSecondary,
                                          ),
                                      ],
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  _miniBadge(badgeLabel, badgeBg, badgeFg),
                                ],
                              ),
                              if (ev.isForRecruiter) ...[
                                const SizedBox(height: 6),
                                const Text(
                                  'Không tính vào điểm phù hợp',
                                  style: TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                              if (ev.criterionValue != null &&
                                  ev.criterionValue!.trim().isNotEmpty) ...[
                                const SizedBox(height: 6),
                                RichText(
                                  text: TextSpan(
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      color: AppColors.textSecondary,
                                    ),
                                    children: [
                                      const TextSpan(
                                        text: 'Yêu cầu: ',
                                        style: TextStyle(
                                          fontWeight: FontWeight.w700,
                                          color: AppColors.navy,
                                        ),
                                      ),
                                      TextSpan(text: ev.criterionValue!.trim()),
                                    ],
                                  ),
                                ),
                              ],
                              if (ev.aiReason != null &&
                                  ev.aiReason!.trim().isNotEmpty) ...[
                                const SizedBox(height: 8),
                                Container(
                                  width: double.infinity,
                                  padding: const EdgeInsets.all(10),
                                  decoration: BoxDecoration(
                                    color: AppColors.snow,
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  child: RichText(
                                    text: TextSpan(
                                      style: const TextStyle(
                                        fontSize: 12.5,
                                        height: 1.4,
                                        color: AppColors.navy,
                                      ),
                                      children: [
                                        TextSpan(
                                          text: ev.isForRecruiter
                                              ? 'Ghi chú: '
                                              : ev.isBySystem
                                                  ? 'Hệ thống: '
                                                  : 'Nhận xét AI: ',
                                          style: const TextStyle(
                                              fontWeight: FontWeight.w700),
                                        ),
                                        TextSpan(text: ev.aiReason!.trim()),
                                      ],
                                    ),
                                  ),
                                ),
                              ],
                            ],
                          ),
                        ),
                      );
                    }),
                  ] else ...[
                    // Tóm tắt tự động khi tin không cài tiêu chí AI (giống Website)
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFE6F0FF).withValues(alpha: 0.45),
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(
                            color: RecruiterPalette.brand
                                .withValues(alpha: 0.2)),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'KỸ NĂNG TRÊN HỒ SƠ',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: AppColors.navy,
                            ),
                          ),
                          const SizedBox(height: 8),
                          if (c.skills.isEmpty)
                            const Text(
                              'Ứng viên chưa khai báo kỹ năng.',
                              style: TextStyle(
                                fontSize: 12.5,
                                fontStyle: FontStyle.italic,
                                color: AppColors.textSecondary,
                              ),
                            )
                          else
                            Wrap(
                              spacing: 6,
                              runSpacing: 6,
                              children: (c.skillItems.isNotEmpty
                                      ? c.skillItems
                                      : c.skills
                                          .map((s) => CandidateSkillItemDto(
                                              skillName: s))
                                          .toList())
                                  .map(
                                    (s) => Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 9, vertical: 5),
                                      decoration: BoxDecoration(
                                        color: Colors.white,
                                        borderRadius: BorderRadius.circular(8),
                                        border:
                                            Border.all(color: AppColors.rule),
                                      ),
                                      child: Text(
                                        s.proficiencyLabelVi != null
                                            ? '${s.skillName} (${s.proficiencyLabelVi})'
                                            : s.skillName,
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.navy,
                                        ),
                                      ),
                                    ),
                                  )
                                  .toList(),
                            ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 10),
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFEEF2FF),
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(color: const Color(0xFFC7D2FE)),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'KINH NGHIỆM ĐÃ KHAI BÁO',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: AppColors.navy,
                            ),
                          ),
                          const SizedBox(height: 8),
                          if (c.workExperiences.isEmpty)
                            const Text(
                              'Ứng viên chưa khai báo kinh nghiệm làm việc.',
                              style: TextStyle(
                                fontSize: 12.5,
                                fontStyle: FontStyle.italic,
                                color: AppColors.textSecondary,
                              ),
                            )
                          else
                            ...c.workExperiences.map(
                              (w) => Padding(
                                padding: const EdgeInsets.only(bottom: 5),
                                child: Text(
                                  '• ${w.position} tại ${w.companyName}',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.navy,
                                  ),
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 10),
                    Container(
                      width: double.infinity,
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(color: AppColors.rule),
                      ),
                      child: const Text(
                        'Tin này không cài đặt tiêu chí sàng lọc AI khi đăng tin.',
                        style: TextStyle(
                          fontSize: 12,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  // ==================== TAB 3: KINH NGHIỆM & CV (ĐỒNG BỘ WEBSITE) ====================
  Widget _buildExperienceCvTab(
    RecruiterProvider rec,
    RecruiterCandidateDetailDto c,
  ) {
    final skillList = c.skillItems.isNotEmpty
        ? c.skillItems
        : c.skills.map((s) => CandidateSkillItemDto(skillName: s)).toList();

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 24),
      children: [
        ResponsiveContainer(
          maxWidth: 880,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // Kỹ năng chuyên môn (Cơ bản / Trung cấp / Nâng cao giống Web)
              Card(
                margin: const EdgeInsets.only(bottom: 12),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Kỹ năng chuyên môn (${skillList.length})',
                        style: const TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                      const SizedBox(height: 10),
                      if (skillList.isEmpty)
                        const Text(
                          'Ứng viên chưa cập nhật danh sách kỹ năng.',
                          style: TextStyle(
                            fontSize: 13,
                            color: AppColors.textSecondary,
                          ),
                        )
                      else
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: skillList.map((skill) {
                            final prof = skill.proficiencyLabelVi;
                            final isAdvanced = prof == 'Nâng cao';
                            final isInter = prof == 'Trung cấp';
                            final bg = isAdvanced
                                ? const Color(0xFFE6F0FF)
                                : isInter
                                    ? const Color(0xFFEEF2FF)
                                    : AppColors.snow;
                            final border = isAdvanced
                                ? const Color(0xFF93C5FD)
                                : isInter
                                    ? const Color(0xFFC7D2FE)
                                    : AppColors.rule;
                            final levelFg = isAdvanced
                                ? const Color(0xFF1E50DC)
                                : isInter
                                    ? const Color(0xFF4338CA)
                                    : AppColors.textSecondary;
                            return Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 11, vertical: 7),
                              decoration: BoxDecoration(
                                color: bg,
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(color: border),
                              ),
                              child: RichText(
                                text: TextSpan(
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.navy,
                                  ),
                                  children: [
                                    TextSpan(text: skill.skillName),
                                    if (prof != null)
                                      TextSpan(
                                        text: ' · $prof',
                                        style: TextStyle(
                                          fontWeight: FontWeight.w700,
                                          color: levelFg,
                                        ),
                                      ),
                                  ],
                                ),
                              ),
                            );
                          }).toList(),
                        ),
                    ],
                  ),
                ),
              ),
              // Kinh nghiệm làm việc & Minh chứng ảnh
              Card(
                margin: const EdgeInsets.only(bottom: 12),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Kinh nghiệm làm việc (${c.workExperiences.length})',
                        style: const TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                      const SizedBox(height: 10),
                      if (c.workExperiences.isEmpty)
                        const Text(
                          'Ứng viên chưa cập nhật kinh nghiệm làm việc.',
                          style: TextStyle(
                            fontSize: 13,
                            color: AppColors.textSecondary,
                          ),
                        )
                      else
                        ...c.workExperiences.map(
                          (w) => Container(
                            margin: const EdgeInsets.only(bottom: 10),
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.snow,
                              borderRadius: BorderRadius.circular(12),
                              border: Border.all(color: AppColors.rule),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  '${w.position} • ${w.companyName}',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w800,
                                    fontSize: 13.5,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 5),
                                Wrap(
                                  spacing: 6,
                                  runSpacing: 4,
                                  crossAxisAlignment: WrapCrossAlignment.center,
                                  children: [
                                    if (w.employmentTypeLabelVi != null)
                                      _miniBadge(
                                        w.employmentTypeLabelVi!,
                                        const Color(0xFFE6F0FF),
                                        const Color(0xFF1E50DC),
                                      ),
                                    if (w.startDate != null &&
                                        w.startDate!.isNotEmpty)
                                      Text(
                                        '🗓️ ${DateFormatter.formatDate(w.startDate)} – ${w.isCurrent ? "Hiện tại" : DateFormatter.formatDate(w.endDate)}',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          color: AppColors.textSecondary,
                                        ),
                                      ),
                                    if (w.isCurrent)
                                      _miniBadge(
                                        'Đang làm việc',
                                        const Color(0xFFDCFCE7),
                                        const Color(0xFF12793A),
                                      ),
                                  ],
                                ),
                                if (w.recurringShift != null &&
                                    w.recurringShift!.trim().isNotEmpty) ...[
                                  const SizedBox(height: 6),
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 8, vertical: 4),
                                    decoration: BoxDecoration(
                                      color: Colors.white,
                                      borderRadius: BorderRadius.circular(8),
                                    ),
                                    child: Text(
                                      '⏰ Ca làm: ${w.recurringShift!.trim()}',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                        color: AppColors.navy,
                                      ),
                                    ),
                                  ),
                                ],
                                if (w.description != null &&
                                    w.description!.trim().isNotEmpty) ...[
                                  const SizedBox(height: 6),
                                  Text(
                                    w.description!.trim(),
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      height: 1.4,
                                    ),
                                  ),
                                ],
                                if (w.evidence.isNotEmpty) ...[
                                  const SizedBox(height: 8),
                                  Wrap(
                                    spacing: 8,
                                    runSpacing: 6,
                                    children: w.evidence.map((ev) {
                                      final isLoading =
                                          _loadingEvidenceIds.contains(ev.id);
                                      return OutlinedButton.icon(
                                        onPressed: isLoading
                                            ? null
                                            : () => _openWorkExperienceEvidence(
                                                  w,
                                                  ev,
                                                ),
                                        style: OutlinedButton.styleFrom(
                                          padding: const EdgeInsets.symmetric(
                                              horizontal: 10, vertical: 6),
                                          visualDensity: VisualDensity.compact,
                                          backgroundColor: Colors.white,
                                        ),
                                        icon: isLoading
                                            ? const SizedBox(
                                                width: 13,
                                                height: 13,
                                                child:
                                                    CircularProgressIndicator(
                                                        strokeWidth: 2),
                                              )
                                            : Icon(
                                                ev.isImage
                                                    ? Icons.image_outlined
                                                    : Icons
                                                        .description_outlined,
                                                size: 15,
                                              ),
                                        label: ConstrainedBox(
                                          constraints: const BoxConstraints(
                                              maxWidth: 180),
                                          child: Text(
                                            ev.originalFileName,
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style: const TextStyle(
                                              fontSize: 12,
                                              fontWeight: FontWeight.w600,
                                            ),
                                          ),
                                        ),
                                      );
                                    }).toList(),
                                  ),
                                ],
                              ],
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
              if (c.coverLetter != null && c.coverLetter!.trim().isNotEmpty)
                Card(
                  margin: const EdgeInsets.only(bottom: 12),
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Lời nhắn từ ứng viên',
                          style: TextStyle(
                            fontSize: 15,
                            fontWeight: FontWeight.w800,
                            color: AppColors.navy,
                          ),
                        ),
                        const SizedBox(height: 8),
                        Container(
                          width: double.infinity,
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color:
                                const Color(0xFFE6F0FF).withValues(alpha: 0.4),
                            borderRadius: BorderRadius.circular(12),
                            border: const Border(
                              left: BorderSide(
                                color: RecruiterPalette.brand,
                                width: 3.5,
                              ),
                            ),
                          ),
                          child: Text(
                            c.coverLetter!.trim(),
                            style: const TextStyle(
                              fontSize: 13,
                              height: 1.45,
                              color: AppColors.navy,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              _buildDocumentsCard(rec, c),
            ],
          ),
        ),
      ],
    );
  }

  // ==================== TAB 4: LỊCH SỬ XỬ LÝ ĐƠN ====================
  Widget _buildHistoryTab(RecruiterCandidateDetailDto c) {
    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(16, 14, 16, 24),
      children: [
        ResponsiveContainer(
          maxWidth: 880,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Lịch sử xử lý đơn',
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                  const SizedBox(height: 10),
                  if (c.statusHistory.isEmpty)
                    const Text(
                      'Chưa có lịch sử cập nhật.',
                      style: TextStyle(
                        fontSize: 13,
                        color: AppColors.textSecondary,
                      ),
                    )
                  else
                    ...c.statusHistory.map((h) {
                      final reason = formatApplicationStatusReasonVi(
                        h.reason,
                        reasonCode: h.reasonCode,
                      );
                      return Container(
                        margin: const EdgeInsets.only(bottom: 10),
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(
                          color: AppColors.snow,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: AppColors.rule),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                StatusBadge(
                                  status: h.toStatus,
                                  jobType: c.jobType,
                                ),
                                const Spacer(),
                                Text(
                                  DateFormatter.formatDateTime(h.changedAtUtc),
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                            ),
                            if (reason != null) ...[
                              const SizedBox(height: 6),
                              Text(
                                reason,
                                style: const TextStyle(
                                  fontSize: 12.5,
                                  height: 1.4,
                                  color: AppColors.navy,
                                ),
                              ),
                            ],
                          ],
                        ),
                      );
                    }),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  Widget _profileTile({
    required String label,
    required String value,
    bool muted = false,
  }) {
    return Container(
      padding: const EdgeInsets.all(10),
      decoration: BoxDecoration(
        color: AppColors.snow,
        borderRadius: BorderRadius.circular(11),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            style: const TextStyle(
              fontSize: 10,
              fontWeight: FontWeight.w700,
              letterSpacing: 0.3,
              color: AppColors.textSecondary,
            ),
          ),
          const SizedBox(height: 3),
          Text(
            value,
            maxLines: 2,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(
              fontSize: 12.5,
              fontWeight: FontWeight.w700,
              color: muted ? AppColors.textSecondary : AppColors.navy,
            ),
          ),
        ],
      ),
    );
  }

  Widget _miniBadge(String label, Color bg, Color fg) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Text(
        label,
        style: TextStyle(
          fontSize: 11,
          fontWeight: FontWeight.w700,
          color: fg,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final c = rec.selectedCandidate;

    final guard = c == null
        ? null
        : evaluateWorkActionGuard(
            jobType: c.jobType,
            workStartsAtUtc: c.workStartsAtUtc,
            workEndsAtUtc: c.workEndsAtUtc,
            firstShiftEndsAtUtc: c.firstShiftEndsAtUtc,
            deadline: c.deadline,
          );

    final aiMatchPercentage =
        requiredCriteriaResultLabel(c?.aiScreeningRecommendation) == null
            ? c?.aiMatchPercentage
            : null;

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      body: c == null
          ? CustomScrollView(
              slivers: [
                SliverAppBar(
                  pinned: true,
                  backgroundColor: RecruiterPalette.surface,
                  surfaceTintColor: Colors.transparent,
                  elevation: 0,
                  title: const Text(
                    'Hồ sơ ứng viên',
                    style: TextStyle(
                      fontSize: 16.5,
                      fontWeight: FontWeight.w700,
                      color: RecruiterPalette.ink,
                    ),
                  ),
                ),
                SliverFillRemaining(
                  child: rec.isLoadingCandidateDetail
                      ? const Center(child: CircularProgressIndicator())
                      : Center(
                          child: Padding(
                            padding: const EdgeInsets.all(24),
                            child: Card(
                              child: Padding(
                                padding: const EdgeInsets.all(20),
                                child: Column(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    const Icon(
                                      Icons.error_outline_rounded,
                                      size: 40,
                                      color: AppColors.error,
                                    ),
                                    const SizedBox(height: 10),
                                    Text(
                                      rec.candidateDetailError ??
                                          'Không thể tải thông tin hồ sơ ứng viên.',
                                      textAlign: TextAlign.center,
                                      style: const TextStyle(
                                        fontSize: 14,
                                        fontWeight: FontWeight.w600,
                                      ),
                                    ),
                                    const SizedBox(height: 14),
                                    FilledButton.icon(
                                      onPressed: () =>
                                          _loadCandidateAndSiblings(
                                        forceReloadSiblings: true,
                                      ),
                                      icon: const Icon(Icons.refresh_rounded,
                                          size: 18),
                                      label: const Text('Thử lại'),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ),
                ),
              ],
            )
          : NestedScrollView(
              headerSliverBuilder: (context, innerBoxIsScrolled) => [
                SliverAppBar(
                  floating: true,
                  snap: true,
                  pinned: false,
                  backgroundColor: RecruiterPalette.surface,
                  surfaceTintColor: Colors.transparent,
                  elevation: 0,
                  title: const Text(
                    'Hồ sơ ứng viên',
                    style: TextStyle(
                      fontSize: 16.5,
                      fontWeight: FontWeight.w700,
                      color: RecruiterPalette.ink,
                    ),
                  ),
                  actions: [
                    TextButton.icon(
                      onPressed: () => showReportDialog(
                        context,
                        targetType: 'APPLICATION',
                        targetId: _activeApplicationId.toString(),
                        targetLabel: '${c.fullName} — ${c.jobTitle}',
                        isCandidateHired: c.status == 'CONFIRMED' ||
                            c.status == 'COMPLETED' ||
                            c.status == 'NO_SHOW',
                      ),
                      icon: const Icon(
                        CupertinoIcons.flag,
                        size: 16,
                        color: RecruiterPalette.danger,
                      ),
                      label: const Text(
                        'Báo cáo',
                        style: TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w600,
                          color: RecruiterPalette.danger,
                        ),
                      ),
                    ),
                  ],
                ),
                // 4 Tab vừa khít chiều ngang 390px — không bị cắt chữ ở tab Lịch sử
                SliverPersistentHeader(
                  pinned: true,
                  delegate: _TabBarHeaderDelegate(
                    TabBar(
                      controller: _tabController,
                      isScrollable: false,
                      padding: const EdgeInsets.symmetric(horizontal: 4),
                      labelPadding: const EdgeInsets.symmetric(horizontal: 4),
                      labelColor: RecruiterPalette.brand,
                      unselectedLabelColor: AppColors.textSecondary,
                      indicatorColor: RecruiterPalette.brand,
                      indicatorWeight: 2.5,
                      labelStyle: const TextStyle(
                        fontSize: 12.2,
                        fontWeight: FontWeight.w700,
                      ),
                      unselectedLabelStyle: const TextStyle(
                        fontSize: 12.2,
                        fontWeight: FontWeight.w600,
                      ),
                      tabs: [
                        const Tab(text: 'Tổng quan'),
                        Tab(
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              const Flexible(
                                child: Text(
                                  'Đánh giá AI',
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                              if (aiMatchPercentage != null) ...[
                                const SizedBox(width: 3),
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 4.5, vertical: 1),
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFE6F0FF),
                                    borderRadius: BorderRadius.circular(999),
                                  ),
                                  child: Text(
                                    formatAiMatchPercentage(aiMatchPercentage),
                                    style: const TextStyle(
                                      fontSize: 9.5,
                                      fontWeight: FontWeight.w800,
                                      color: Color(0xFF1E50DC),
                                    ),
                                  ),
                                ),
                              ],
                            ],
                          ),
                        ),
                        const Tab(text: 'CV & KN'),
                        Tab(
                          text: c.statusHistory.isNotEmpty
                              ? 'Lịch sử (${c.statusHistory.length})'
                              : 'Lịch sử',
                        ),
                      ],
                    ),
                  ),
                ),
              ],
              body: TabBarView(
                controller: _tabController,
                children: [
                  RefreshIndicator(
                    onRefresh: () =>
                        _loadCandidateAndSiblings(forceReloadSiblings: true),
                    child: _buildOverviewTab(rec, c),
                  ),
                  RefreshIndicator(
                    onRefresh: () =>
                        _loadCandidateAndSiblings(forceReloadSiblings: true),
                    child: _buildAiTab(rec, c),
                  ),
                  RefreshIndicator(
                    onRefresh: () =>
                        _loadCandidateAndSiblings(forceReloadSiblings: true),
                    child: _buildExperienceCvTab(rec, c),
                  ),
                  RefreshIndicator(
                    onRefresh: () =>
                        _loadCandidateAndSiblings(forceReloadSiblings: true),
                    child: _buildHistoryTab(c),
                  ),
                ],
              ),
            ),
      bottomNavigationBar: (c != null &&
              (c.status == 'PENDING' ||
                  (c.status == 'CONFIRMED' && guard != null) ||
                  (c.status == 'COMPLETED' && c.canSubmitReview)))
          ? Container(
              key: const Key('candidate_sticky_action_bar'),
              decoration: BoxDecoration(
                color: Colors.white,
                border: Border(top: BorderSide(color: AppColors.rule)),
                boxShadow: [
                  BoxShadow(
                    color: Colors.black.withValues(alpha: 0.05),
                    blurRadius: 8,
                    offset: const Offset(0, -2),
                  ),
                ],
              ),
              child: SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(14, 10, 14, 10),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      if (c.status == 'PENDING')
                        Builder(
                          builder: (_) {
                            final shiftAvailable = c.shiftVacancies -
                                c.shiftConfirmedCount -
                                c.shiftActiveOfferedCount;
                            final isShiftFull =
                                c.shiftVacancies > 0 && shiftAvailable <= 0;
                            final isHeldByPendingOffers = isShiftFull &&
                                c.shiftConfirmedCount < c.shiftVacancies &&
                                c.shiftActiveOfferedCount > 0;
                            final cannotSendOffer = !c.canSendOffer;
                            final offerBtnLabel = cannotSendOffer
                                ? 'Tin đã đóng / không thể mời'
                                : isHeldByPendingOffers
                                ? 'Đang giữ đủ chỗ (Chờ phản hồi)'
                                : isShiftFull
                                    ? (c.isProjectDeadline
                                        ? 'Đã đủ chỉ tiêu tuyển'
                                        : 'Ca làm đã đủ người')
                                    : 'Gửi lời mời nhận việc';
                            return Column(
                              mainAxisSize: MainAxisSize.min,
                              crossAxisAlignment: CrossAxisAlignment.stretch,
                              children: [
                                if (cannotSendOffer) ...[
                                  Container(
                                    margin: const EdgeInsets.only(bottom: 8),
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 10, vertical: 7),
                                    decoration: BoxDecoration(
                                      color: const Color(0xFFFFFBEB),
                                      borderRadius: BorderRadius.circular(10),
                                      border: Border.all(
                                          color: const Color(0xFFFDE68A)),
                                    ),
                                    child: const Text(
                                      'Tin tuyển dụng đã đóng, hết hạn hoặc không còn mở tuyển nên không thể gửi lời mời mới.',
                                      style: TextStyle(
                                        fontSize: 12,
                                        color: Color(0xFF92400E),
                                      ),
                                    ),
                                  ),
                                ],
                                Row(
                                  children: [
                                    OutlinedButton.icon(
                                      onPressed: rec.isSubmitting
                                          ? null
                                          : _showRejectDialog,
                                      style: OutlinedButton.styleFrom(
                                        foregroundColor: AppColors.error,
                                        side: const BorderSide(
                                            color: AppColors.error),
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 14, vertical: 12),
                                      ),
                                      icon: const Icon(Icons.close, size: 17),
                                      label: const Text(
                                        'Từ chối',
                                        maxLines: 1,
                                        softWrap: false,
                                      ),
                                    ),
                                    const SizedBox(width: 10),
                                    Expanded(
                                      child: ElevatedButton.icon(
                                        onPressed: rec.isSubmitting ||
                                                isShiftFull ||
                                                cannotSendOffer
                                            ? null
                                            : () => _confirmAndSendOffer(c),
                                    style: ElevatedButton.styleFrom(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 12, vertical: 12),
                                    ),
                                      icon: Icon(
                                        isShiftFull || cannotSendOffer
                                            ? Icons.block_rounded
                                            : Icons.send_rounded,
                                        size: 17,
                                      ),
                                      label: Text(
                                        offerBtnLabel,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          );
                          },
                        ),
                      if (c.status == 'CONFIRMED' && guard != null) ...[
                        if ((!guard.canConfirmComplete &&
                                guard.completeDisabledReason != null) ||
                            (c.isProjectDeadline &&
                                !guard.canReportNoShow &&
                                guard.noShowDisabledReason != null))
                          Container(
                            margin: const EdgeInsets.only(bottom: 8),
                            padding: const EdgeInsets.symmetric(
                                horizontal: 10, vertical: 6),
                            decoration: BoxDecoration(
                              color: AppColors.butter.withValues(alpha: 0.45),
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: Row(
                              children: [
                                const Icon(Icons.schedule_outlined,
                                    size: 15, color: AppColors.navy),
                                const SizedBox(width: 6),
                                Expanded(
                                  child: Text(
                                    !guard.canConfirmComplete &&
                                            guard.completeDisabledReason != null
                                        ? guard.completeDisabledReason!
                                        : guard.noShowDisabledReason!,
                                    style: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w600,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        Row(
                          children: [
                            Tooltip(
                              message: !guard.canReportNoShow &&
                                      guard.noShowDisabledReason != null
                                  ? guard.noShowDisabledReason!
                                  : '',
                              child: OutlinedButton.icon(
                                onPressed: rec.isSubmitting ||
                                        !guard.canReportNoShow
                                    ? null
                                    : () => _showNoShowDialog(
                                          isProject: c.isProjectDeadline,
                                        ),
                                style: OutlinedButton.styleFrom(
                                  foregroundColor: AppColors.error,
                                  side: BorderSide(
                                    color: guard.canReportNoShow
                                        ? AppColors.error
                                        : AppColors.rule,
                                  ),
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 12, vertical: 12),
                                ),
                                icon: const Icon(Icons.person_off_outlined,
                                    size: 17),
                                label: Text(
                                  c.isProjectDeadline
                                      ? 'Không bàn giao'
                                      : 'Báo vắng',
                                  maxLines: 1,
                                  softWrap: false,
                                ),
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: ElevatedButton.icon(
                                onPressed: rec.isSubmitting ||
                                        !guard.canConfirmComplete
                                    ? null
                                    : () => _confirmAndComplete(c),
                                style: ElevatedButton.styleFrom(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 12, vertical: 12),
                                ),
                                icon: const Icon(Icons.verified_rounded,
                                    size: 17),
                                label: Text(
                                  c.isProjectDeadline
                                      ? 'Nghiệm thu & Hoàn thành'
                                      : 'Xác nhận hoàn thành',
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ],
                      if (c.status == 'COMPLETED' && c.canSubmitReview)
                        ElevatedButton.icon(
                          onPressed:
                              rec.isSubmitting ? null : _showReviewDialog,
                          icon: const Icon(Icons.star_rate_rounded, size: 18),
                          label: const Text('Đánh giá ứng viên'),
                        ),
                    ],
                  ),
                ),
              ),
            )
          : null,
    );
  }
}

class _TabBarHeaderDelegate extends SliverPersistentHeaderDelegate {
  final TabBar tabBar;

  const _TabBarHeaderDelegate(this.tabBar);

  @override
  double get minExtent => tabBar.preferredSize.height + 1;

  @override
  double get maxExtent => tabBar.preferredSize.height + 1;

  @override
  Widget build(
    BuildContext context,
    double shrinkOffset,
    bool overlapsContent,
  ) {
    return Container(
      decoration: const BoxDecoration(
        color: RecruiterPalette.surface,
        border: Border(bottom: BorderSide(color: RecruiterPalette.border)),
      ),
      child: tabBar,
    );
  }

  @override
  bool shouldRebuild(covariant _TabBarHeaderDelegate oldDelegate) =>
      tabBar != oldDelegate.tabBar;
}
