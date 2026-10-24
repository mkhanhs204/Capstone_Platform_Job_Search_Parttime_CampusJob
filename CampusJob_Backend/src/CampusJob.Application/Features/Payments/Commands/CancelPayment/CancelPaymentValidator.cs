using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Payments.Commands.CancelPayment;

public class CancelPaymentValidator
{
    public void Validate(CancelPaymentCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.OrderCode <= 0)
        {
            errors[nameof(command.OrderCode)] = new[] { "OrderCode must be a positive number." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
