import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../providers/job_provider.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/job_card.dart';
import 'job_detail_screen.dart';

class SavedJobsScreen extends StatefulWidget {
  final VoidCallback? onExploreJobs;

  const SavedJobsScreen({super.key, this.onExploreJobs});

  @override
  State<SavedJobsScreen> createState() => _SavedJobsScreenState();
}

class _SavedJobsScreenState extends State<SavedJobsScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<JobProvider>().fetchSavedJobs();
    });
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Việc làm đã lưu'),
      ),
      body: RefreshIndicator(
        onRefresh: () => jobProvider.fetchSavedJobs(),
        child: jobProvider.isLoading
            ? const Center(child: CircularProgressIndicator())
            : jobProvider.savedJobs.isEmpty
                ? EmptyState(
                    icon: Icons.bookmark_border,
                    title: 'Chưa có việc làm nào được lưu',
                    description:
                        'Nhấn vào biểu tượng bookmark trên thẻ việc làm để lưu lại và ứng tuyển sau.',
                    buttonText: 'Khám phá ngay',
                    onButtonPressed: () {
                      if (widget.onExploreJobs != null) {
                        widget.onExploreJobs!();
                      } else if (Navigator.canPop(context)) {
                        Navigator.pop(context);
                      }
                    },
                  )
                : ListView.builder(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 16, vertical: 12),
                    itemCount: jobProvider.savedJobs.length,
                    itemBuilder: (context, index) {
                      final job = jobProvider.savedJobs[index];
                      return JobCard(
                        job: job,
                        onTap: () {
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => JobDetailScreen(jobId: job.id),
                            ),
                          );
                        },
                        onToggleSave: () {
                          jobProvider.toggleSaveJob(job.id);
                        },
                      );
                    },
                  ),
      ),
    );
  }
}
