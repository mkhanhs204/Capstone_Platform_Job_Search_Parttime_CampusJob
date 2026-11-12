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
export function expandWorkOccurrences<T extends ApplicationWork>(work:T, from: string, to: string): T[] {
 const type=normalizeJobType(work.jobType)
 if(type===3)return work.deadline ? [{...work,
 workDate:new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Ho_Chi_Minh'}).format(new Date(work.deadline)),
 startTime:'',
 endTime:''}] : []
 if(type!==2)return [work]
 let days:number[];try{days=JSON.parse(work.recurringDaysOfWeek||'[]')}catch{return []}
 const start=[from,work.recurringStartDate||from].sort().at(-1)!,end=[to,work.recurringEndDate||to].sort()[0]
 const output:T[]=[];const d=new Date(start+'T00:00:00Z');
 for(let n=0;n<367 && d.toISOString().slice(0,10)<=end;n++,d.setUTCDate(d.getUTCDate()+1)) if(days.includes(d.getUTCDay()||7))output.push({...work,
 workDate:d.toISOString().slice(0,10)})
 return output
}
