import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../models/shift_model.dart';
import '../../providers/application_provider.dart';
import '../../providers/job_provider.dart';
import '../../widgets/shift_card.dart';

class JobDetailScreen extends StatefulWidget {
  final int jobId;

  const JobDetailScreen({super.key, required this.jobId});

  @override
  State<JobDetailScreen> createState() => _JobDetailScreenState();
}

class _JobDetailScreenState extends State<JobDetailScreen> {
  JobShiftDetailDto? _selectedShift;
  final _coverLetterController = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<JobProvider>().fetchJobDetail(widget.jobId);
    });
  }

  @override
  void dispose() {
    _coverLetterController.dispose();
    super.dispose();
  }

  void _showApplyDialog() {
    if (_selectedShift == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng chọn một ca làm việc để nộp đơn ứng tuyển!'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận ứng tuyển'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Bạn đang đăng ký ca làm: ${_selectedShift!.workDate} (${_selectedShift!.startTime} - ${_selectedShift!.endTime})',
              style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: _coverLetterController,
              decoration: const InputDecoration(
                labelText: 'Lời nhắn gửi nhà tuyển dụng (không bắt buộc)',
                hintText: 'Giới thiệu ngắn gọn lý do bạn phù hợp...',
              ),
              maxLines: 3,
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () async {
              Navigator.pop(ctx);
              final appProvider = context.read<ApplicationProvider>();
              final success = await appProvider.applyForShift(
                jobId: widget.jobId,
                jobTimeSlotId: _selectedShift!.id,
                coverLetter: _coverLetterController.text,
              );

              if (!mounted) return;

              if (success) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(
                    content: Text('Nộp đơn ứng tuyển ca làm việc thành công!'),
                    backgroundColor: AppColors.success,
                  ),
                );
                // Refresh detail
                context.read<JobProvider>().fetchJobDetail(widget.jobId);
              } else if (appProvider.errorMessage != null) {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(appProvider.errorMessage!),
                    backgroundColor: AppColors.error,
                  ),
                );
              }
            },
            child: const Text('Nộp đơn ngay'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();
    final job = jobProvider.selectedJobDetail;

    if (jobProvider.isLoadingDetail || job == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết việc làm')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }

    return Scaffold(
      appBar: AppBar(
        title: Text(
          job.title,
          style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
        ),
        actions: [
          IconButton(
            icon: Icon(
              job.isSaved ? Icons.bookmark : Icons.bookmark_border,
              color: job.isSaved ? AppColors.primary : null,
            ),
            onPressed: () {
              jobProvider.toggleSaveJob(job.id);
            },
          ),
        ],
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // Tiêu đề & Công ty
            Text(
              job.title,
              style: const TextStyle(
                fontSize: 20,
                fontWeight: FontWeight.w800,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(height: 4),
            Row(
              children: [
                const Icon(Icons.business, size: 16, color: AppColors.textMuted),
                const SizedBox(width: 4),
                Text(
                  job.recruiter.companyName,
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 12),

            // Card thông tin lương & địa chỉ
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: AppColors.primaryContainer.withValues(alpha: 0.4),
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: AppColors.primaryContainer),
              ),
              child: Column(
                children: [
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Text(
                        'Mức lương:',
                        style: TextStyle(
                            fontSize: 14, color: AppColors.textSecondary),
                      ),
                      Text(
                        CurrencyFormatter.formatSalaryDisplay(
                          salaryDisplay: job.salaryDisplay,
                          salaryType: job.salaryType,
                          salary: job.salary,
                          salaryPerHour: job.salaryPerHour,
                        ),
                        style: const TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: AppColors.primaryDark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Icon(Icons.location_on,
                          size: 16, color: AppColors.primary),
                      const SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          job.address,
                          style: const TextStyle(
                            fontSize: 13,
                            color: AppColors.textPrimary,
                          ),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
            const SizedBox(height: 20),

            // Mô tả công việc
            const Text(
              'Mô tả công việc',
              style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 6),
            Text(
              job.description,
              style: const TextStyle(
                fontSize: 14,
                color: AppColors.textSecondary,
                height: 1.5,
              ),
            ),
            const SizedBox(height: 16),

            // Yêu cầu công việc
            if (job.requirements != null && job.requirements!.isNotEmpty) ...[
              const Text(
                'Yêu cầu công việc',
                style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
              ),
              const SizedBox(height: 6),
              Text(
                job.requirements!,
                style: const TextStyle(
                  fontSize: 14,
                  color: AppColors.textSecondary,
                  height: 1.5,
                ),
              ),
              const SizedBox(height: 16),
            ],

            // Danh sách ca làm việc (Chọn ca để ứng tuyển)
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  'Chọn ca làm việc để ứng tuyển',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
                ),
                Text(
                  '${job.shifts.length} ca',
                  style: const TextStyle(
                    fontSize: 12,
                    color: AppColors.textMuted,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 8),

            if (job.shifts.isEmpty)
              const Text(
                'Hiện tại công việc này chưa có ca làm mở thêm.',
                style: TextStyle(color: AppColors.textMuted),
              )
            else
              ListView.builder(
                shrinkWrap: true,
                physics: const NeverScrollableScrollPhysics(),
                itemCount: job.shifts.length,
                itemBuilder: (context, index) {
                  final shift = job.shifts[index];
                  final isSelected = _selectedShift?.id == shift.id;

                  return ShiftCard(
                    shift: shift,
                    isSelected: isSelected,
                    onSelect: () {
                      setState(() {
                        _selectedShift = shift;
                      });
                    },
                  );
                },
              ),
            const SizedBox(height: 80),
          ],
        ),
      ),
      bottomSheet: Container(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
        decoration: BoxDecoration(
          color: Colors.white,
          boxShadow: [
            BoxShadow(
              color: Colors.black.withValues(alpha: 0.06),
              blurRadius: 10,
              offset: const Offset(0, -3),
            ),
          ],
        ),
        child: SafeArea(
          child: ElevatedButton(
            onPressed: job.hasApplied ? null : _showApplyDialog,
            child: Text(
              job.hasApplied ? 'Đã nộp đơn ứng tuyển' : 'Ứng tuyển ngay',
            ),
          ),
        ),
      ),
    );
  }
}
