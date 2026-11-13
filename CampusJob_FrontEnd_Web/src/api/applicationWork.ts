import { normalizeJobType, formatDaysOfWeekVi } from './recruiters'
export interface ApplicationWork {
 jobType?: number | string;
 jobRecurringShiftId?: number | null;
 recurringShiftName?: string | null;
 recurringDaysOfWeek?: string | null;
 recurringStartDate?: string | null;
 recurringEndDate?: string | null;
 workStartsAtUtc?: string | null;
 workEndsAtUtc?: string | null;
 deadline?: string | null;
 isRemote?: boolean;
 salaryType?: number | string;
 workDate?: string;
 startTime?: string;
 endTime?: string;
}
export const normalizeWork = (raw: any): ApplicationWork => ({
 jobType:raw.jobType,
 jobRecurringShiftId:raw.jobRecurringShiftId == null ? null : Number(raw.jobRecurringShiftId),
 recurringShiftName:raw.recurringShiftName,
 recurringDaysOfWeek:raw.recurringDaysOfWeek,
 recurringStartDate:raw.recurringStartDate,
 recurringEndDate:raw.recurringEndDate,
 workStartsAtUtc:raw.workStartsAtUtc,
 workEndsAtUtc:raw.workEndsAtUtc,
 deadline:raw.deadline,
 isRemote:Boolean(raw.isRemote),
 salaryType:raw.salaryType
})
const date = (value?: string | null) => value && !value.startsWith('0001-') ? new Date(value).toLocaleDateString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh'}) : '—'
export function formatWorkSummary(work: ApplicationWork): string {
 const type=normalizeJobType(work.jobType)
 if(type===3)return 'Dự án · Hạn bàn giao: '+date(work.deadline)
 const hours=(work.startTime||'').slice(0,5)+'–'+(work.endTime||'').slice(0,5)
 if(type===2)return (work.recurringShiftName||'Nhóm ca')+' · '+formatDaysOfWeekVi(work.recurringDaysOfWeek)+' · '+hours+' · '+date(work.recurringStartDate)+' đến '+date(work.recurringEndDate)
 return date(work.workDate)+' · '+hours
}

export function formatWithdrawalWarning(work: ApplicationWork): string {
 const type = normalizeJobType(work.jobType)
 const target = type === 3 ? "dự án này" : type === 2 ? "nhóm ca định kỳ này" : "ca làm này"
 return `Sau khi rút, bạn không thể ứng tuyển lại ${target}.`
}
