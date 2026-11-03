using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers.Models;

// Internal read model; only the mapped inbox DTO is returned to clients.
public sealed record OfferInboxEntry(ApplicationEntity Application, bool HasConfirmedShiftConflict);
