using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;

public sealed record GetMyJobOffersQuery(int PageNumber = 1, int PageSize = 20, ApplicationStatus? Status = null);
