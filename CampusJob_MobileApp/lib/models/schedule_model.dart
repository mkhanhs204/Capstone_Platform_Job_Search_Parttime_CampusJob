class TimeSlotItemDto {
  final int timeSlotId;
  final String startTime;
  final String endTime;

  TimeSlotItemDto({
    required this.timeSlotId,
    required this.startTime,
    required this.endTime,
  });

  factory TimeSlotItemDto.fromJson(Map<String, dynamic> json) {
    return TimeSlotItemDto(
      timeSlotId: (json['timeSlotId'] as num?)?.toInt() ?? 0,
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
    );
  }
}

class WeeklyDayScheduleDto {
  final String dayOfWeek;
  final List<TimeSlotItemDto> busySlots;

  WeeklyDayScheduleDto({
    required this.dayOfWeek,
    required this.busySlots,
  });

  factory WeeklyDayScheduleDto.fromJson(Map<String, dynamic> json) {
    final slots = (json['busySlots'] as List<dynamic>?)
            ?.map((e) => TimeSlotItemDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];

    return WeeklyDayScheduleDto(
      dayOfWeek: (json['dayOfWeek'] ?? '').toString(),
      busySlots: slots,
    );
  }
}

class SpecificBusyDateItemDto {
  final int id;
  final String busyDate;
  final int? timeSlotId;
  final String startTime;
  final String endTime;
  final String? note;

  SpecificBusyDateItemDto({
    required this.id,
    required this.busyDate,
    this.timeSlotId,
    required this.startTime,
    required this.endTime,
    this.note,
  });

  factory SpecificBusyDateItemDto.fromJson(Map<String, dynamic> json) {
    return SpecificBusyDateItemDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      busyDate: (json['busyDate'] ?? '').toString(),
      timeSlotId: (json['timeSlotId'] as num?)?.toInt(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      note: json['note'] as String?,
    );
  }
}

class JobSeekerScheduleOverviewDto {
  final String jobSeekerId;
  final List<TimeSlotItemDto> availableGridSlots;
  final List<WeeklyDayScheduleDto> weeklySchedule;
  final List<SpecificBusyDateItemDto> specificBusyDates;

  JobSeekerScheduleOverviewDto({
    required this.jobSeekerId,
    required this.availableGridSlots,
    required this.weeklySchedule,
    required this.specificBusyDates,
  });

  factory JobSeekerScheduleOverviewDto.fromJson(Map<String, dynamic> json) {
    final gridSlots = (json['availableGridSlots'] as List<dynamic>?)
            ?.map((e) => TimeSlotItemDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final weekly = (json['weeklySchedule'] as List<dynamic>?)
            ?.map((e) => WeeklyDayScheduleDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];
    final specific = (json['specificBusyDates'] as List<dynamic>?)
            ?.map((e) =>
                SpecificBusyDateItemDto.fromJson(e as Map<String, dynamic>))
            .toList() ??
        [];

    return JobSeekerScheduleOverviewDto(
      jobSeekerId: (json['jobSeekerId'] ?? '').toString(),
      availableGridSlots: gridSlots,
      weeklySchedule: weekly,
      specificBusyDates: specific,
    );
  }
}
