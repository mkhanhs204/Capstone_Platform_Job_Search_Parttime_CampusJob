namespace CampusJob.Application.Features.Users.Queries.GetUserAccounts;

public class GetUserAccountsQuery
{
    public string? Search { get; set; }

    public string? Role { get; set; }

    public string? Status { get; set; }

    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}