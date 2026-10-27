using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogDetail;

public sealed class GetSystemLogDetailValidator
{
    public void Validate(long? id)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (id <= 0)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(id)] = ["Id must be greater than zero."]
            });
        }
    }
}
