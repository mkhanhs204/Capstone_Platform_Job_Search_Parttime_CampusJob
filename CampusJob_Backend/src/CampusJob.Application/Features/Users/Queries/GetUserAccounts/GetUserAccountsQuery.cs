namespace CampusJob.Application.Features.Users.Queries.GetUserAccounts;

public record GetUserAccountsQuery(
    string? Search = null,
    string? Role = null,
    string? Status = null,
    int PageNumber = 1,
    int PageSize = 20
);
