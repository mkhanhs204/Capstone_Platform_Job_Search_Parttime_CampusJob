namespace CampusJob.Application.Features.Account.Commands.UploadAvatar;

public sealed record UploadAvatarCommand(
    Stream FileStream,
    string FileName,
    string ContentType,
    long FileLength
);
