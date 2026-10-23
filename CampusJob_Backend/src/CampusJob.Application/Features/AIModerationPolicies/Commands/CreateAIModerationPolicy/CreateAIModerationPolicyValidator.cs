using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.CreateAIModerationPolicy;

public class CreateAIModerationPolicyValidator
{
    public void Validate(CreateAIModerationPolicyCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Policy rule name
        if (string.IsNullOrWhiteSpace(command.RuleName))
        {
            errors[nameof(command.RuleName)] = new[] { "Policy rule name is required." };
        }
        else if (command.RuleName.Trim().Length > 150)
        {
            errors[nameof(command.RuleName)] = new[] { "Policy rule name must not exceed 150 characters." };
        }

        // 2. Rule scope
        if (string.IsNullOrWhiteSpace(command.RuleScope))
        {
            errors[nameof(command.RuleScope)] = new[] { "Rule scope is required." };
        }
        else
        {
            var scope = command.RuleScope.Trim().ToUpperInvariant();
            var allowedScopes = new[] { "JOB", "POST", "COMMENT", "REVIEW", "ALL" };

            if (!allowedScopes.Contains(scope))
            {
                errors[nameof(command.RuleScope)] = new[] { "Rule scope must be JOB, POST, COMMENT, REVIEW, or ALL." };
            }
        }

        // 3. Confidence threshold
        if (!command.ConfidenceThreshold.HasValue)
        {
            errors[nameof(command.ConfidenceThreshold)] = new[] { "Confidence threshold is required." };
        }
        else
        {
            var threshold = command.ConfidenceThreshold.Value;

            if (threshold < 0 || threshold > 100)
            {
                errors[nameof(command.ConfidenceThreshold)] = new[] { "Confidence threshold must be between 0 and 100." };
            }
            else if (decimal.Round(threshold, 2) != threshold)
            {
                errors[nameof(command.ConfidenceThreshold)] = new[] { "Confidence threshold cannot have more than 2 decimal places." };
            }
        }

        // 4. Moderation action
        if (string.IsNullOrWhiteSpace(command.ModerationAction))
        {
            errors[nameof(command.ModerationAction)] = new[] { "Moderation action is required." };
        }
        else
        {
            var action = command.ModerationAction.Trim().ToUpperInvariant();
            var allowedActions = new[] { "FLAG", "HIDE", "PENDING_REVIEW" };

            if (!allowedActions.Contains(action))
            {
                errors[nameof(command.ModerationAction)] = new[] { "Moderation action must be FLAG, HIDE, or PENDING_REVIEW." };
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
