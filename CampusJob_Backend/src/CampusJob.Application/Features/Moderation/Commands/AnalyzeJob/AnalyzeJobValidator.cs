using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeJobValidator
{
    public const int MaxTextLength = 20_000;

    public void Validate(AnalyzeJobCommand command)
    {
        if (command is null)
            throw new AppException(ErrorCode.AiModerationInputRequired);

        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.Title))
            errors[nameof(command.Title)] = ["Job title is required."];
        else if (command.Title.Trim().Length > 150)
            errors[nameof(command.Title)] = ["Job title cannot exceed 150 characters."];

        if (string.IsNullOrWhiteSpace(command.Description))
            errors[nameof(command.Description)] = ["Job description is required."];

        if (string.IsNullOrWhiteSpace(command.Address))
            errors[nameof(command.Address)] = ["Workplace address is required."];
        else if (command.Address.Trim().Length > 255)
            errors[nameof(command.Address)] = ["Workplace address cannot exceed 255 characters."];

        if (command.Salary is < 0)
            errors[nameof(command.Salary)] = ["Salary must be greater than or equal to 0."];

        if (command.CandidateCriteria is null)
        {
            errors[nameof(command.CandidateCriteria)] =
                ["Candidate criteria cannot be null."];
        }
        else
        {
            for (var i = 0; i < command.CandidateCriteria.Count; i++)
            {
                var criterion = command.CandidateCriteria[i];
                var field = $"CandidateCriteria[{i}]";

                if (criterion is null)
                {
                    errors[field] = ["Candidate criterion cannot be null."];
                    continue;
                }

                if (string.IsNullOrWhiteSpace(criterion.CriterionName)
                    || criterion.CriterionName.Trim().Length > 150)
                {
                    errors[$"{field}.CriterionName"] =
                        ["Criterion name must contain 1 to 150 characters."];
                }

                if (string.IsNullOrWhiteSpace(criterion.CriterionValue)
                    || criterion.CriterionValue.Trim().Length > 500)
                {
                    errors[$"{field}.CriterionValue"] =
                        ["Criterion value must contain 1 to 500 characters."];
                }
            }
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var textLength = (long)command.Title.Length
            + command.Description.Length
            + (command.Requirements?.Length ?? 0)
            + command.Address.Length
            + command.CandidateCriteria!.Sum(criterion =>
                (long)criterion.CriterionName.Length + criterion.CriterionValue.Length);

        if (textLength > MaxTextLength)
            throw new AppException(ErrorCode.AiModerationTextTooLong);
    }
}
