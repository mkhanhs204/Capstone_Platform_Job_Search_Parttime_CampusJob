using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.UploadCv;

public class UploadCvValidator
{
    public const int MaxFileBytes = 5 * 1024 * 1024;

    public string Validate(UploadCvCommand command)
    {
        if (command.FileStream is null || !command.FileStream.CanRead || command.Length <= 0)
            throw new AppException(ErrorCode.CvFileRequired);
        if (command.Length > MaxFileBytes)
            throw new AppException(ErrorCode.CvFileTooLarge);

        // Browsers may send a Windows path even when the API runs on Linux.
        var name = command.FileName?.Replace('\\', '/').Split('/').Last().Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl))
            throw new AppException(ErrorCode.CvFileNameInvalid);
        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(command.ContentType?.Trim(), "application/pdf", StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.CvFileFormatInvalid);
        return name;
    }

    public async Task<MemoryStream> ReadValidatedContentAsync(UploadCvCommand command, CancellationToken cancellationToken)
    {
        var content = new MemoryStream();
        try
        {
            var buffer = new byte[81920];
            int read;
            // Bound actual bytes, including non-seekable streams and untrusted length declarations.
            while ((read = await command.FileStream!.ReadAsync(
                buffer.AsMemory(0, (int)Math.Min(buffer.Length, MaxFileBytes + 1L - content.Length)), cancellationToken)) > 0)
            {
                await content.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                if (content.Length > MaxFileBytes)
                    throw new AppException(ErrorCode.CvFileTooLarge);
            }
            if (content.Length == 0) throw new AppException(ErrorCode.CvFileRequired);
            if (content.Length != command.Length || !HasPdfEnvelope(content.GetBuffer(), (int)content.Length))
                throw new AppException(ErrorCode.CvFileFormatInvalid);
            content.Position = 0;
            return content;
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }
    }

    private static bool HasPdfEnvelope(byte[] bytes, int length)
    {
        // Basic format screening, not a full PDF parser or malware scanner.
        if (length < 14 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8) || bytes[6] != '.') return false;
        if (!((bytes[5] == '1' && bytes[7] is >= (byte)'0' and <= (byte)'7') ||
              (bytes[5] == '2' && bytes[7] == '0'))) return false;
        while (length > 0 && bytes[length - 1] is 0 or 9 or 10 or 12 or 13 or 32) length--;
        return length >= 5 && bytes.AsSpan(length - 5, 5).SequenceEqual("%%EOF"u8);
    }
}
