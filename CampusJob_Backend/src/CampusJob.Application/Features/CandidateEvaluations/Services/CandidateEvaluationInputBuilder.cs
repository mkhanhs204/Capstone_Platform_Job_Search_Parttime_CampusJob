using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features
    .CandidateEvaluations.Services;

public sealed class CandidateEvaluationInputBuilder(
    ICandidateDocumentReader documentReader)
{
    public async Task<CandidateEvaluationInput> BuildAsync(
        string jobTitle,
        string jobDescription,
        IReadOnlyList<CandidateCriterionInput> criteria,
        string jobSeekerId,
        string? cvSnapshotUrl,
        string? coverLetter,
        IReadOnlyList<JobSeekerPortfolioMedia> portfolioSnapshot,
        CancellationToken cancellationToken = default)
    {
        var documents = new List<CandidateDocument>();
        var textSources = new List<CandidateTextSource>();

        if (!string.IsNullOrWhiteSpace(cvSnapshotUrl))
        {
            var cv = await documentReader.ReadCvAsync(
                cvSnapshotUrl,
                jobSeekerId,
                cancellationToken);

            documents.Add(cv);
        }

        if (!string.IsNullOrWhiteSpace(coverLetter))
        {
            textSources.Add(new CandidateTextSource(
                "cover-letter",
                coverLetter.Trim()));
        }

        var orderedPortfolio = portfolioSnapshot
            .OrderBy(media => media.DisplayOrder)
            .ThenBy(media => media.Id)
            .ToArray();

        foreach (var media in orderedPortfolio)
        {
            if (!string.IsNullOrWhiteSpace(media.Caption))
            {
                textSources.Add(new CandidateTextSource(
                    $"portfolio:{media.Id}:caption",
                    media.Caption.Trim()));
            }
        }

        var imageSources = orderedPortfolio
            .Where(media =>
                media.MediaType == PortfolioMediaType.Image)
            .Take(3)
            .ToArray();

        foreach (var media in imageSources)
        {
            var image = await documentReader
                .ReadPortfolioImageAsync(
                    media.Id,
                    media.MediaUrl,
                    cancellationToken);

            documents.Add(image);
        }

        return new CandidateEvaluationInput(
            JobTitle: jobTitle,
            JobDescription: jobDescription,
            Criteria: criteria,
            TextSources: textSources,
            Documents: documents);
    }
}