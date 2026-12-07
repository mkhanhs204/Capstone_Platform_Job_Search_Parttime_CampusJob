import { apiClient } from "./client"

export interface TimeSlotItemDto {
  timeSlotId: number
  startTime: string // "07:00:00"
  endTime: string   // "12:00:00"
}

export interface WeeklyDayScheduleDto {
  dayOfWeek: string // "MONDAY", "TUESDAY", ...
  busySlots: TimeSlotItemDto[]
}

export interface SpecificBusyDateItemDto {
  id: number
  busyDate: string // YYYY-MM-DD
  timeSlotId?: number
  startTime: string
  endTime: string
  note?: string
}

export interface JobSeekerScheduleOverviewDto {
  jobSeekerId: string
  availableGridSlots: TimeSlotItemDto[]
  weeklySchedule: WeeklyDayScheduleDto[]
  specificBusyDates: SpecificBusyDateItemDto[]
  hasConfiguredWeeklySchedule?: boolean
}

export interface WeeklyDayBusySlotsInput {
  dayOfWeek: string
  timeSlotIds: number[]
}

export interface UpdateWeeklyScheduleCommand {
  days: WeeklyDayBusySlotsInput[]
}

export interface AddSpecificBusyDateRequest {
  busyDate: string // YYYY-MM-DD
  startTime: string // "HH:mm"
  endTime: string   // "HH:mm"
  note?: string
}

export const schedulesApi = {
  /**
   * Lấy tổng quan thời khóa biểu (khung giờ mẫu, lịch tuần, lịch bận đột xuất)
   */
  async getMySchedule(): Promise<JobSeekerScheduleOverviewDto> {
    const res = await apiClient.get<JobSeekerScheduleOverviewDto>("/job-seekers/me/schedule")
    return res.data
  },

  /**
   * Cập nhật các ô bận trong tuần
   */
  async updateWeeklySchedule(payload: UpdateWeeklyScheduleCommand): Promise<WeeklyDayScheduleDto[]> {
    const res = await apiClient.put<WeeklyDayScheduleDto[]>("/job-seekers/me/schedule/weekly", payload)
    return res.data
  },

  /**
   * Thêm một ngày bận đột xuất / lịch thi
   */
  async addSpecificBusyDate(payload: AddSpecificBusyDateRequest): Promise<SpecificBusyDateItemDto> {
    const res = await apiClient.post<SpecificBusyDateItemDto>("/job-seekers/me/schedule/specific-busy-dates", payload)
    return res.data
  },

  /**
   * Xóa một ngày bận đột xuất
   */
  async deleteSpecificBusyDate(busyDateId: number): Promise<void> {
    await apiClient.delete(`/job-seekers/me/schedule/specific-busy-dates/${busyDateId}`)
  },
}
