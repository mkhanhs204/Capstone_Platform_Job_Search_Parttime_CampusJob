class JobShiftDetailDto {
  final int id;
  final String workDate;
  final String startTime;
  final String endTime;
  final int vacancies;
  final int remainingVacancies;

  JobShiftDetailDto({
    required this.id,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    required this.vacancies,
    required this.remainingVacancies,
  });

  factory JobShiftDetailDto.fromJson(Map<String, dynamic> json) {
    return JobShiftDetailDto(
      id: json['id'] as int? ?? 0,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      vacancies: json['vacancies'] as int? ?? 0,
      remainingVacancies: json['remainingVacancies'] as int? ?? 0,
    );
  }

  bool get isAvailable => remainingVacancies > 0;
}
