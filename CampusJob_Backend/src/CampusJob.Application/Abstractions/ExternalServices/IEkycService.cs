namespace CampusJob.Application.Abstractions.ExternalServices;

public record CccdOcrResult(
    string? IdNumber,
    string? IdNumberMasked,
    string? FullName,
    string? DateOfBirth,
    string? Gender,
    string? Nationality,
    string? ProvinceName,
    string? ExpiryDate,
    bool IsExpired,
    bool IsValidId
);

public record FaceMatchResult(
    bool IsMatched,
    double SimilarityScore,
    double Distance,
    double Threshold,
    string ModelUsed
);

public record EkycVerificationResult(
    bool Success,
    string Message,
    bool IsVerified,
    CccdOcrResult? Ocr,
    FaceMatchResult? FaceMatch
);

public interface IEkycService
{
    Task<EkycVerificationResult> VerifyIdentityAsync(
        Stream cardImageStream,
        string cardImageFileName,
        Stream selfieImageStream,
        string selfieImageFileName,
        CancellationToken cancellationToken = default);

    Task<CccdOcrResult?> ExtractCccdInfoAsync(
        Stream cardImageStream,
        string cardImageFileName,
        CancellationToken cancellationToken = default);
}
