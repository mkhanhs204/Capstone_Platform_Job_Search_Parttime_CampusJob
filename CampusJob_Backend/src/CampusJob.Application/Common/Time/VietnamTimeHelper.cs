using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Common.Time
{
    public static class VietnamTimeHelper
    {
        private static readonly TimeSpan VietnameUtcOffset = TimeSpan.FromHours(7);

        // Quy doi UTC+7 sang UTC+7 sang UTC
        public static DateTime GetShiftStartUtc(JobTimeSlot shift)
        {
            var localStart = shift.WorkDate.ToDateTime(TimeOnly.FromTimeSpan(shift.StartTime), DateTimeKind.Unspecified);
            return DateTime.SpecifyKind(localStart - VietnameUtcOffset, DateTimeKind.Utc);
        }

        // Quy doi UTC sang UTC+7
        public static DateTime GetShiftEndUtc(JobTimeSlot shift)
        {
            var localEnd = shift.WorkDate.ToDateTime(TimeOnly.FromTimeSpan(shift.EndTime),DateTimeKind.Unspecified);
            return DateTime.SpecifyKind(localEnd - VietnameUtcOffset, DateTimeKind.Utc);
        }
    }
}
