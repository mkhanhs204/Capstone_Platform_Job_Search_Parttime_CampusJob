using System.Buffers.Binary;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.WorkExperiences.Evidence;

public sealed class WorkExperienceEvidenceValidator
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public (string Name, string Format, string ContentType) Validate(UploadWorkExperienceEvidenceCommand command)
    {
        if (command.Content is null || !command.Content.CanRead || command.Length <= 0) throw new AppException(ErrorCode.WorkExperienceEvidenceFileRequired);
        if (command.Length > MaxBytes) throw new AppException(ErrorCode.WorkExperienceEvidenceTooLarge);
        var name = command.FileName?.Replace('\\', '/').Split('/').Last().Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl)) throw new AppException(ErrorCode.WorkExperienceEvidenceNameInvalid);
        var extension = Path.GetExtension(name).ToLowerInvariant();
        var type = command.ContentType?.Trim().ToLowerInvariant();
        return (extension, type) switch
        {
            (".jpg" or ".jpeg", "image/jpeg") => (name, "jpg", type),
            (".png", "image/png") => (name, "png", type),
            (".webp", "image/webp") => (name, "webp", type),
            _ => throw new AppException(ErrorCode.WorkExperienceEvidenceFormatInvalid)
        };
    }
    public async Task<MemoryStream> ReadAsync(UploadWorkExperienceEvidenceCommand command, string format, CancellationToken token)
    {
        var content = new MemoryStream();
        try
        {
            var buffer = new byte[81920]; int read;
            while ((read = await command.Content!.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, MaxBytes + 1L - content.Length)), token)) > 0)
            {
                await content.WriteAsync(buffer.AsMemory(0, read), token);
                if (content.Length > MaxBytes) throw new AppException(ErrorCode.WorkExperienceEvidenceTooLarge);
            }
            if (content.Length == 0) throw new AppException(ErrorCode.WorkExperienceEvidenceFileRequired);
            if (content.Length != command.Length || !HasEnvelope(content.GetBuffer().AsSpan(0, (int)content.Length), format))
                throw new AppException(ErrorCode.WorkExperienceEvidenceFormatInvalid);
            content.Position = 0; return content;
        }
        catch { await content.DisposeAsync(); throw; }
    }
    // Basic format screening; the image storage provider additionally decodes/re-encodes the image.
    private static bool HasEnvelope(ReadOnlySpan<byte> bytes, string format) => format switch
    {
        "jpg" => bytes.Length >= 4 && bytes[0] == 255 && bytes[1] == 216 && bytes[^2] == 255 && bytes[^1] == 217,
        "png" => bytes.Length >= 45 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            bytes.Slice(12, 4).SequenceEqual("IHDR"u8) && bytes.Slice(bytes.Length - 8, 4).SequenceEqual("IEND"u8),
        "webp" => bytes.Length >= 20 && bytes[..4].SequenceEqual("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4, 4)) == bytes.Length - 8 &&
            (bytes.Slice(12, 4).SequenceEqual("VP8 "u8) || bytes.Slice(12, 4).SequenceEqual("VP8L"u8) || bytes.Slice(12, 4).SequenceEqual("VP8X"u8)),
        _ => false
    };
}
