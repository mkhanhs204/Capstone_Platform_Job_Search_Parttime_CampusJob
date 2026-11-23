using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Account.Commands.UpdateProfile;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Account.Queries.GetMyProfile;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class AccountProfileTests
{
    [Fact]
    public async Task GetMyProfile_ShouldReturnProfile_WhenUserIsAuthenticated()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        fakeRepo.Users.Add(new User
        {
            Id = "user-100",
            Username = "student01",
            Email = "student01@campusjob.vn",
            FullName = "Nguyen Van A",
            Role = new Role { Name = "JOBSEEKER" },
            AccountStatus = AccountStatus.Active,
            EmailVerifiedAtUtc = DateTime.UtcNow
        });

        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new GetMyProfileHandler(fakeRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetMyProfileQuery());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student01", result.Value.Username);
        Assert.Equal("Nguyen Van A", result.Value.FullName);
        Assert.Equal("JOBSEEKER", result.Value.Role);
        Assert.True(result.Value.IsEmailVerified);
    }

    [Fact]
    public async Task GetMyProfile_ShouldThrowAppException_WhenUserIdIsEmpty()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUser = new FakeCurrentUser(null);
        var handler = new GetMyProfileHandler(fakeRepo, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetMyProfileQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetMyProfile_ShouldThrowAppException_WhenUserNotFound()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUser = new FakeCurrentUser("non-existent-user");
        var handler = new GetMyProfileHandler(fakeRepo, fakeUser);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(new GetMyProfileQuery()));
        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenFullNameIsEmpty(string emptyName)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand(emptyName, "0901234567", null, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.FullName)));
    }

    [Fact]
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenFullNameExceeds100Characters()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var longName = new string('A', 101);
        var command = new UpdateMyProfileCommand(longName, "0901234567", null, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.FullName)));
    }

    [Theory]
    [InlineData("123456")]          // Quá ngắn
    [InlineData("0123456789")]        // Đầu số 01 không hợp lệ di động
    [InlineData("abcdefghij")]        // Chứa chữ
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenPhoneNumberIsInvalid(string invalidPhone)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand("Nguyen Van A", invalidPhone, null, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.PhoneNumber)));
    }

    [Fact]
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenDateOfBirthIsInFuture()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5));
        var command = new UpdateMyProfileCommand("Nguyen Van A", "0901234567", futureDate, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.DateOfBirth)));
    }

    [Theory]
    [InlineData(10)]  // Quá nhỏ tuổi (<15)
    [InlineData(105)] // Quá lớn tuổi (>100)
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenAgeIsInvalid(int invalidAge)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var birthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-invalidAge));
        var command = new UpdateMyProfileCommand("Nguyen Van A", "0901234567", birthDate, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.DateOfBirth)));
    }

    [Fact]
    public async Task UpdateMyProfile_ShouldUpdateSuccessfully_WhenCommandIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        fakeRepo.Users.Add(new User
        {
            Id = "user-100",
            Username = "user100",
            FullName = "Old Name",
            Role = new Role { Name = "RECRUITER" }
        });
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand("New Full Name", "0901234567", new DateOnly(2002, 5, 20), Gender.Female);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("New Full Name", result.Value.FullName);
        Assert.Equal("0901234567", result.Value.PhoneNumber);
        Assert.Equal(Gender.Female, result.Value.Gender);
        Assert.Equal("RECRUITER", result.Value.Role);
        Assert.Equal(1, fakeUow.SaveCount);
    }

    [Fact]
    public async Task UploadAvatar_ShouldThrowValidationException_WhenFileIsNotSupportedImage()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeStorage = new FakeFileStorage();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UploadAvatarHandler(fakeRepo, fakeStorage, fakeUow, fakeUser);

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var command = new UploadAvatarCommand(stream, "document.pdf", "application/pdf", 1024);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey("File"));
    }

    [Fact]
    public async Task UploadAvatar_ShouldThrowValidationException_WhenFileSizeExceeds2MB()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeStorage = new FakeFileStorage();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UploadAvatarHandler(fakeRepo, fakeStorage, fakeUow, fakeUser);

        using var stream = new MemoryStream();
        var command = new UploadAvatarCommand(stream, "avatar.png", "image/png", 3 * 1024 * 1024); // 3MB

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey("File"));
    }

    [Fact]
    public async Task UploadAvatar_ShouldUploadAndSaveAvatar_WhenFileIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var user = new User { Id = "user-100", Username = "user100", AvatarUrl = null };
        fakeRepo.Users.Add(user);

        var fakeStorage = new FakeFileStorage();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UploadAvatarHandler(fakeRepo, fakeStorage, fakeUow, fakeUser);

        using var stream = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF });
        var command = new UploadAvatarCommand(stream, "my-photo.jpg", "image/jpeg", 50000);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.StartsWith("https://res.cloudinary.com", result.Value);
        Assert.Equal(result.Value, user.AvatarUrl);
        Assert.Equal(1, fakeUow.SaveCount);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; set; }
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => !string.IsNullOrEmpty(UserId);

        public FakeCurrentUser(string? userId) => UserId = userId;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = new();

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.PhoneNumber == phoneNumber));

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.PhoneNumber == phoneNumber && (excludeUserId == null || u.Id != excludeUserId)));

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

        public Task<User?> GetForAvatarUpdateAsync(string userId, CancellationToken cancellationToken = default) =>
            GetByIdWithRoleAsync(userId, cancellationToken);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Email == email));

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => string.Equals(u.Username, username.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => string.Equals(u.Email, identifier.Trim(), StringComparison.OrdinalIgnoreCase) || string.Equals(u.Username, identifier.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.Email == email));

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.Username == username));

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult<Role?>(null);

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default) =>
            Task.FromResult($"https://res.cloudinary.com/demo/image/upload/{fileName}");

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
