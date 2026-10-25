using System;
using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting
{
    public class UpdateJobPostingValidator
    {
        public void Validate(UpdateJobPostingCommand command)
        {
            var errors = new Dictionary<string, string[]>();

            if (command.JobId <= 0)
                errors["JobId"] = ["A valid JobId is required."];

            if (command.CategoryId <= 0)
                errors["CategoryId"] = ["A valid CategoryId greater than 0 is required."];

            if (string.IsNullOrWhiteSpace(command.Title))
                errors["Title"] = ["Job title is required."];
            else if (command.Title.Trim().Length > 150)
                errors["Title"] = ["Job title must not exceed 150 characters."];

            if (string.IsNullOrWhiteSpace(command.Description))
                errors["Description"] = ["Job description is required."];

            if (string.IsNullOrWhiteSpace(command.Address))
                errors["Address"] = ["Workplace address is required."];
            else if (command.Address.Trim().Length > 255)
                errors["Address"] = ["Workplace address must not exceed 255 characters."];

            if (command.Latitude.HasValue != command.Longitude.HasValue)
            {
                errors["Location"] = ["Both Latitude and Longitude must be provided together, or both omitted."];
            }
            else if (command.Latitude.HasValue && command.Longitude.HasValue)
            {
                if (command.Latitude.Value is < -90 or > 90)
                    errors["Latitude"] = ["Latitude must be between -90 and 90."];
                if (command.Longitude.Value is < -180 or > 180)
                    errors["Longitude"] = ["Longitude must be between -180 and 180."];
            }

            if (command.Salary.HasValue && command.Salary.Value < 0)
                errors["Salary"] = ["Salary must be greater than or equal to 0."];

            var nowUtc = DateTime.UtcNow;
            if (command.ExpiredAtUtc.HasValue && command.ExpiredAtUtc.Value <= nowUtc)
                errors["ExpiredAtUtc"] = ["Job expiration time must be in the future."];

            if (command.Shifts is null || command.Shifts.Count == 0)
            {
                errors["Shifts"] = ["At least one work shift (job_time_slot) is required."];
            }
            else
            {
                var shiftErrors = new List<string>();
                var today = DateOnly.FromDateTime(nowUtc);

                for (int i = 0; i < command.Shifts.Count; i++)
                {
                    var shift = command.Shifts[i];
                    // Ca lam moi them vao (id == null) khong duoc nam trong ngay qua khu
                    if (!shift.Id.HasValue && shift.WorkDate < today)
                        shiftErrors.Add($"Shift #{i + 1}: New shift WorkDate({shift.WorkDate:yyyy-MM-dd}) cannot be in the past.");

                    if (shift.StartTime < TimeSpan.Zero || shift.EndTime > TimeSpan.FromHours(24) || shift.StartTime >= shift.EndTime)shiftErrors.Add($"Shift#{i + 1}:StartTime({shift.StartTime} must be strictly earlier than EndTime({shift.EndTime}).");

                    if (shift.Vacancies <= 0)
                        shiftErrors.Add($"Shift #{i + 1}: Vacancies must be greater than 0.");
                }

                // Kiem tra khong trung lap Id ca lam trong request
                var duplicateShiftIds = command.Shifts
                    .Where(s => s.Id.HasValue)
                    .GroupBy(s => s.Id!.Value)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();

                if (duplicateShiftIds.Count > 0)
                    shiftErrors.Add($"Duplicate shift Id(s) in request: {string.Join(", ", duplicateShiftIds)}.");

                // Kiem tra cac ca lam cung ngay khong duoc giao nhau
                var shiftsByDate = command.Shifts.Select((s, index) => new { Shift = s, Index = index + 1 }).GroupBy(x => x.Shift.WorkDate);
                foreach (var dateGroup in shiftsByDate)
                {
                    var ordered = dateGroup.OrderBy(s => s.Shift.StartTime).ToList();
                    for (int i = 0; i < ordered.Count - 1; i++)
                    {
                        var current = ordered[i];
                        var next = ordered[i + 1];
                        if (current.Shift.StartTime < next.Shift.EndTime && next.Shift.StartTime < current.Shift.EndTime)
                        {
                            shiftErrors.Add(
                                $"Shift #{current.Index} and Shift #{next.Index} on {dateGroup.Key:yyyy-MM-dd} overlap ({current.Shift.StartTime}-{current.Shift.EndTime} vs {next.Shift.StartTime}-{next.Shift.EndTime}).");
                        }
                    }
                }

                if (shiftErrors.Count > 0)
                    errors["Shifts"] = shiftErrors.ToArray();

            }

            if (command.RequiredSkills is { Count: > 0 })
            {
                var duplicateSkills = command.RequiredSkills
                    .GroupBy(s => s.SkillId)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();

                if (duplicateSkills.Count > 0)
                    errors["RequiredSkills"] = [$"Duplicate SkillId(s) found: {string.Join(", ", duplicateSkills)}."];
            }

            if (command.CandidateCriteria is { Count: > 0 })
            {
                var criteriaErrors = new List<string>();
                for (int i = 0; i < command.CandidateCriteria.Count; i++)
                {
                    var c = command.CandidateCriteria[i];
                    if (string.IsNullOrWhiteSpace(c.CriterionName))
                        criteriaErrors.Add($"Criterion #{i + 1}: CriterionName is required.");
                    else if (c.CriterionName.Trim().Length > 150)
                        criteriaErrors.Add($"Criterion #{i + 1}: CriterionName must not exceed 150 characters.");
                    if (string.IsNullOrWhiteSpace(c.CriterionValue))
                        criteriaErrors.Add($"Criterion #{i + 1}: CriterionValue is required.");
                    else if (c.CriterionValue.Trim().Length > 500)
                        criteriaErrors.Add($"Criterion #{i + 1}: CriterionValue must not exceed 500 characters.");
                }
                if (criteriaErrors.Count > 0)
                    errors["CandidateCriteria"] = criteriaErrors.ToArray();
            }
            if (errors.Count > 0)
                throw new ValidationException(errors);
        }

    }
}

