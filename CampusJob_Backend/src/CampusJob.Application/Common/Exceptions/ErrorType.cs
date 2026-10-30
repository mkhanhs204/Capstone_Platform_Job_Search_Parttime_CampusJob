namespace CampusJob.Application.Common.Exceptions;

public enum ErrorType
{
    Unexpected,
    Validation,
    NotFound,
    Conflict,
    Unauthenticated,
    Forbidden,
    Unavailable
}
