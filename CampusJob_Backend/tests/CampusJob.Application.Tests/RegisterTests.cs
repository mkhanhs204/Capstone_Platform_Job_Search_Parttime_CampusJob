using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class RegisterTests
{
    private static RegisterCommand CreateValidJobSeekerCommand() => new()
    {
        FullName = "Nguyen Van A",
        Username = "nguyenvana",
        Email = "NguyenVanA@student.edu.vn",
        PhoneNumber = "0912345678",
        AccountType = "JOBSEEKER",
        CompanyName = null,
        Password = "Password@123",
        ConfirmPassword = "Password@123",
        AgreeTerms = true
    };

    private static RegisterCommand CreateValidRecruiterCommand() => new()
    {
        FullName = "Tran Thi B",
        Username = "tranthib_hr",
        Email = "hr@campuscoffee.vn",
        PhoneNumber = "+84987654321",
        AccountType = "RECRUITER",
        CompanyName = "  Campus Coffee Co.  ",
        Password = "Password@123",
        ConfirmPassword = "Password@123",
        AgreeTerms = true
    };

    // =========================================================================
    // PHẦN 1: UNIT TEST CHO INPUT VALIDATION (AuthValidationRules.ValidateRegister)
    // =========================================================================

    [Fact]
    public void ValidateRegister_ShouldPass_WhenJobSeekerCommandIsValid()
    {
        var command = CreateValidJobSeekerCommand();

        var exception = Record.Exception(() => AuthValidationRules.ValidateRegister(command));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateRegister_ShouldPass_WhenRecruiterCommandIsValid()
    {
        var command = CreateValidRecruiterCommand();

        var exception = Record.Exception(() => AuthValidationRules.ValidateRegister(command));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRegister_ShouldRequirePhoneForJobSeekerWithEmailOtp(string? phone)
    {
        var command = CreateValidJobSeekerCommand();
        command.PhoneNumber = phone;

        var exception = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.Contains(nameof(RegisterCommand.PhoneNumber), exception.Errors.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRegister_ShouldThrowValidationException_WhenFullNameIsEmpty(string fullName)
    {
        var command = CreateValidJobSeekerCommand();
        command.FullName = fullName;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.FullName)));
    }

    [Fact]
    public void ValidateRegister_ShouldThrowValidationException_WhenFullNameExceedsMaxLength()
    {
        var command = CreateValidJobSeekerCommand();
        command.FullName = new string('A', AuthValidationRules.MaxFullNameLength + 1); // 101 ký tự

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.FullName)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRegister_ShouldThrowValidationException_WhenUsernameIsEmpty(string username)
    {
        var command = CreateValidJobSeekerCommand();
        command.Username = username;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Username)));
    }

    [Fact]
    public void ValidateRegister_ShouldThrowValidationException_WhenUsernameExceedsMaxLength()
    {
        var command = CreateValidJobSeekerCommand();
        command.Username = new string('u', AuthValidationRules.MaxUsernameLength + 1); // 31 ký tự

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Username)));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("ab")]
    [InlineData("abc")]
    public void ValidateRegister_ShouldThrowValidationException_WhenUsernameIsShorterThanMinLength(string shortUsername)
    {
        var command = CreateValidJobSeekerCommand();
        command.Username = shortUsername;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Username)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plainaddress")]
    [InlineData("@missingusername.com")]
    [InlineData("username@.com")]
    [InlineData("username@domain")]
    public void ValidateRegister_ShouldThrowValidationException_WhenEmailFormatIsInvalid(string invalidEmail)
    {
        var command = CreateValidJobSeekerCommand();
        command.Email = invalidEmail;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Email)));
    }

    [Theory]
    [InlineData("12345678")]          // Quá ngắn (< 9 chữ số)
    [InlineData("1234567890123456")]  // Quá dài (> 15 chữ số)
    [InlineData("09123abcde")]        // Chứa chữ cái
    [InlineData("0912-345-678")]      // Chứa ký tự gạch ngang
    public void ValidateRegister_ShouldThrowValidationException_WhenPhoneNumberFormatIsInvalid(string invalidPhone)
    {
        var command = CreateValidJobSeekerCommand();
        command.PhoneNumber = invalidPhone;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.PhoneNumber)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Short1!")]           // < 8 ký tự
    [InlineData("NoNumbersHere!")]    // Không có chữ số
    [InlineData("NoSpecialChar123")]  // Không có ký tự đặc biệt
    public void ValidateRegister_ShouldThrowValidationException_WhenPasswordIsWeak(string weakPassword)
    {
        var command = CreateValidJobSeekerCommand();
        command.Password = weakPassword;
        command.ConfirmPassword = weakPassword;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.Password)));
    }

    [Fact]
    public void ValidateRegister_ShouldThrowValidationException_WhenConfirmPasswordDoesNotMatch()
    {
        var command = CreateValidJobSeekerCommand();
        command.Password = "Password@123";
        command.ConfirmPassword = "Password@999";

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.ConfirmPassword)));
    }

    [Fact]
    public void ValidateRegister_ShouldThrowValidationException_WhenAgreeTermsIsFalse()
    {
        var command = CreateValidJobSeekerCommand();
        command.AgreeTerms = false;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.AgreeTerms)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ADMIN")]
    [InlineData("MODERATOR")]
    [InlineData("GUEST")]
    public void ValidateRegister_ShouldThrowValidationException_WhenAccountTypeIsNotPermitted(string invalidRole)
    {
        var command = CreateValidJobSeekerCommand();
        command.AccountType = invalidRole;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.AccountType)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRegister_ShouldThrowValidationException_WhenRecruiterMissingCompanyName(string? companyName)
    {
        var command = CreateValidRecruiterCommand();
        command.CompanyName = companyName;

        var ex = Assert.Throws<ValidationException>(() => AuthValidationRules.ValidateRegister(command));

        Assert.True(ex.Errors.ContainsKey(nameof(RegisterCommand.CompanyName)));
    }

    // =========================================================================
    // PHẦN 2: UNIT TEST CHO BUSINESS LOGIC TRONG HANDLER (RegisterHandler)
    // =========================================================================

    [Fact]
    public async Task HandleAsync_ShouldRegisterJobSeekerSuccessfully_WhenCommandIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();
        command.Email = "  Student01@CampusJob.VN  "; // Kiểm tra chuẩn hóa chữ thường + cắt khoảng trắng

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student01@campusjob.vn", result.Value.Email);
        Assert.Equal("PENDING_VERIFICATION", result.Value.AccountStatus);

        // Kiểm tra User được lưu
        Assert.NotNull(fakeRepo.AddedUser);
        Assert.Equal("student01@campusjob.vn", fakeRepo.AddedUser!.Email);
        Assert.Equal("nguyenvana", fakeRepo.AddedUser.Username);
        Assert.Equal("HASHED_Password@123", fakeRepo.AddedUser.PasswordHash);
        Assert.Equal(AccountStatus.PendingVerification, fakeRepo.AddedUser.AccountStatus);

        // Kiểm tra hồ sơ JobSeeker được tạo, không tạo Recruiter
        Assert.NotNull(fakeRepo.AddedJobSeeker);
        Assert.Equal(fakeRepo.AddedUser.Id, fakeRepo.AddedJobSeeker!.Id);
        Assert.Equal(ProfileVisibility.Hidden, fakeRepo.AddedJobSeeker.ProfileVisibility);
        Assert.Equal(4326, fakeRepo.AddedJobSeeker.Location.SRID);
        Assert.Null(fakeRepo.AddedRecruiter);

        // Kiểm tra đã gọi SaveChanges, tạo OTP và gửi Email qua SendOtpEmailAsync
        Assert.Equal(1, fakeUow.SaveChangesCount);
        Assert.Equal("student01@campusjob.vn", fakeSession.LastEmailForOtp);
        Assert.Equal(OtpPurpose.EmailVerification, fakeSession.LastOtpPurpose);
        Assert.Equal("student01@campusjob.vn", fakeEmail.LastRecipient);
        Assert.Equal("Nguyen Van A", fakeEmail.LastRecipientName);
        Assert.Equal("654321", fakeEmail.LastOtpCode);
        Assert.Equal(OtpPurpose.EmailVerification, fakeEmail.LastOtpPurpose);
    }

    [Fact]
    public async Task HandleAsync_ShouldRegisterRecruiterSuccessfully_WhenCommandIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidRecruiterCommand();

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(fakeRepo.AddedUser);
        Assert.Null(fakeRepo.AddedJobSeeker);

        // Kiểm tra Recruiter & RecruiterQuota được tạo đúng
        Assert.NotNull(fakeRepo.AddedRecruiter);
        Assert.Equal(fakeRepo.AddedUser!.Id, fakeRepo.AddedRecruiter!.Id);
        Assert.Equal("Campus Coffee Co.", fakeRepo.AddedRecruiter.CompanyName);
        Assert.False(fakeRepo.AddedRecruiter.IsVerified);

        Assert.NotNull(fakeRepo.AddedQuota);
        Assert.Equal(fakeRepo.AddedUser.Id, fakeRepo.AddedQuota!.RecruiterId);
        Assert.Equal(5, fakeRepo.AddedQuota.NormalPostsRemaining);
        Assert.Equal(3, fakeRepo.AddedQuota.UrgentPostsRemaining);
        Assert.Equal(1, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenEmailAlreadyExists()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { EmailExists = true };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.EmailAlreadyExists, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenUsernameAlreadyExists()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { UsernameExists = true };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.UsernameAlreadyExists, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
        Assert.Null(fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task HandleAsync_ShouldAllowUpdatingEmailAndResendingOtp_WhenUsernameExistsInPendingVerification()
    {
        // Arrange: User previously registered with typo email 'wrong@gmail.com' and username 'nguyenvana'
        var pendingUser = new User
        {
            Id = "user-123",
            Username = "nguyenvana",
            Email = "wrong@gmail.com",
            AccountStatus = AccountStatus.PendingVerification,
            RoleId = 1
        };

        var fakeRepo = new FakeUserRepository
        {
            ExistingUserByUsername = pendingUser,
            UsernameExists = true
        };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();
        command.Email = "correct@gmail.com"; // User corrected their email!

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("correct@gmail.com", result.Value.Email);
        Assert.Equal("correct@gmail.com", pendingUser.Email);
        Assert.Equal(1, fakeUow.SaveChangesCount);
        Assert.Equal("correct@gmail.com", fakeEmail.LastRecipient);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowAppException_WhenRoleDoesNotExistInDatabase()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository { ReturnNullRole = true };
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender();

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.InvalidRegistrationRole, ex.ErrorCode);
        Assert.Equal(0, fakeUow.SaveChangesCount);
    }

    [Fact]
    public async Task HandleAsync_ShouldThrowEmailSendingFailed_WhenEmailServiceFails()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeHasher = new FakePasswordHasher();
        var fakeSession = new FakeAuthSessionService();
        var fakeEmail = new FakeEmailSender { ThrowEmailFailed = true };

        var handler = new RegisterHandler(fakeRepo, fakeUow, fakeHasher, fakeSession, fakeEmail);
        var command = CreateValidJobSeekerCommand();

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AppException>(() => handler.HandleAsync(command));
        Assert.Equal(ErrorCode.EmailSendingFailed, ex.ErrorCode);
    }

    // =========================================================================
    // TEST DOUBLES (FAKES) PHỤC VỤ CÔ LẬP UNIT TEST
    // =========================================================================

    private sealed class FakeUserRepository : IUserRepository
    {
        public bool EmailExists { get; set; }
        public bool UsernameExists { get; set; }
        public bool PhoneExists { get; set; }

        public Task<User?> GetByPhoneNumberWithRoleAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public Task<bool> ExistsByPhoneNumberAsync(string phoneNumber, string? excludeUserId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(PhoneExists);
        public bool ReturnNullRole { get; set; }

        public User? AddedUser { get; private set; }
        public JobSeeker? AddedJobSeeker { get; private set; }
        public Recruiter? AddedRecruiter { get; private set; }
        public RecruiterQuota? AddedQuota { get; private set; }

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(EmailExists);

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(UsernameExists);

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
        {
            if (ReturnNullRole)
                return Task.FromResult<Role?>(null);

            return Task.FromResult<Role?>(new Role { Id = 1, Name = roleName });
        }

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
        {
            AddedUser = user;
            return Task.CompletedTask;
        }

        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default)
        {
            AddedJobSeeker = jobSeeker;
            return Task.CompletedTask;
        }

        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default)
        {
            AddedRecruiter = recruiter;
            AddedQuota = quota;
            return Task.CompletedTask;
        }

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public User? ExistingUserByUsername { get; set; }

        public Task<User?> GetByUsernameWithRoleAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingUserByUsername);

        public Task<User?> GetByUsernameOrEmailWithRoleAsync(string identifier, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string HashPassword(string password) => $"HASHED_{password}";
        public bool VerifyPassword(string password, string passwordHash) => passwordHash == $"HASHED_{password}";
    }

    private sealed class FakeAuthSessionService : IAuthSessionService
    {
        public string? LastEmailForOtp { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }

        public Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
        {
            LastEmailForOtp = email;
            LastOtpPurpose = purpose;
            return Task.FromResult("654321");
        }

        public Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(1L);

        public Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(2L);

        public Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AuthSessionData?>(null);

        public Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool ThrowEmailFailed { get; set; }
        public string? LastRecipient { get; private set; }
        public string? LastRecipientName { get; private set; }
        public string? LastOtpCode { get; private set; }
        public OtpPurpose? LastOtpPurpose { get; private set; }
        public string? LastSubject { get; private set; }
        public string? LastBody { get; private set; }

        public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (ThrowEmailFailed)
                throw new AppException(ErrorCode.EmailSendingFailed);

            LastRecipient = to;
            LastSubject = subject;
            LastBody = htmlBody;
            return Task.CompletedTask;
        }

        public Task SendOtpEmailAsync(
            string to,
            string? recipientName,
            string otpCode,
            OtpPurpose purpose,
            CancellationToken cancellationToken = default)
        {
            if (ThrowEmailFailed)
                throw new AppException(ErrorCode.EmailSendingFailed);

            LastRecipient = to;
            LastRecipientName = recipientName;
            LastOtpCode = otpCode;
            LastOtpPurpose = purpose;
            return Task.CompletedTask;
        }
    }
}
