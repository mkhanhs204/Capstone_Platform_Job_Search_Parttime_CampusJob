using System.Security.Claims;
using CampusJob.API.Controllers;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Payments.Commands.CancelPayment;
using CampusJob.Application.Features.Payments.Commands.DeductPostingQuota;
using CampusJob.Application.Features.Payments.Queries.GetPaymentStatus;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CampusJob.Integration.Tests;

public class TestCurrentUser : ICurrentUser
{
    public string? UserId { get; set; } = "recruiter_me";
    public string? Email { get; set; } = "recruiter@example.com";
    public string? Role { get; set; } = "RECRUITER";
    public bool IsAuthenticated => !string.IsNullOrEmpty(UserId);
}

public class FakeUnitOfWork : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public class FakePackagePurchaseRepository : IPackagePurchaseRepository
{
    public List<RecruiterPackagePurchase> Items { get; } = new();

    public Task<RecruiterPackagePurchase?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));

    public Task<RecruiterPackagePurchase?> GetByOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(x => x.OrderCode == orderCode));

    public Task<IReadOnlyList<RecruiterPackagePurchase>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Items.Where(x => x.RecruiterId == recruiterId).ToList());

    public Task<CampusJob.Application.Common.Models.PaginatedResult<RecruiterPackagePurchase>> GetByRecruiterIdAsync(
        string recruiterId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var filtered = Items.Where(x => x.RecruiterId == recruiterId).ToList();
        var paged = filtered.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new CampusJob.Application.Common.Models.PaginatedResult<RecruiterPackagePurchase>(paged, filtered.Count, pageNumber, pageSize));
    }

    public Task<IReadOnlyList<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status = null,
        DateTime? fromDateUtc = null,
        DateTime? toDateUtc = null,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<RecruiterPackagePurchase>>(Items.Where(x => x.RecruiterId == recruiterId).ToList());

    public Task<CampusJob.Application.Common.Models.PaginatedResult<RecruiterPackagePurchase>> GetTransactionHistoryAsync(
        string recruiterId,
        PaymentStatus? status,
        DateTime? fromDateUtc,
        DateTime? toDateUtc,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var filtered = Items.Where(x => x.RecruiterId == recruiterId).ToList();
        if (status.HasValue) filtered = filtered.Where(x => x.Status == status.Value).ToList();
        var paged = filtered.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new CampusJob.Application.Common.Models.PaginatedResult<RecruiterPackagePurchase>(paged, filtered.Count, pageNumber, pageSize));
    }

    public Task<bool> ExistsOrderCodeAsync(long orderCode, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(x => x.OrderCode == orderCode));

    public Task AddAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
    {
        Items.Add(purchase);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RecruiterPackagePurchase purchase, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<CampusJob.Application.Common.Models.PaginatedResult<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>> GetManagerTransactionsAsync(
        string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
        => Task.FromResult(new CampusJob.Application.Common.Models.PaginatedResult<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>(new List<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>(), 0, pageNumber, pageSize));

    public Task<CampusJob.Application.Features.Payments.DTOs.TransactionSummaryDto> GetTransactionSummaryAsync(
        string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
        => Task.FromResult(new CampusJob.Application.Features.Payments.DTOs.TransactionSummaryDto(0, 0, 0, 0, 0));

    public Task<IReadOnlyList<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>> GetAllFilteredTransactionsAsync(
        string? search, string? recruiterId, PaymentStatus? status, DateTime? fromDateUtc, DateTime? toDateUtc, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>>(new List<CampusJob.Application.Features.Payments.DTOs.ManagerTransactionItemDto>());
}

public class AuthorizeAndIdorBehaviorTests
{
    [Fact]
    public async Task RecruitersController_GetQuota_ShouldReturnForbid_WhenAccessingOtherRecruiterId()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new RecruitersController(null!, null!, null!, null!, testUser);

        var result = await controller.GetQuota("recruiter_victim", CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task RecruitersController_GetQuotaHistory_ShouldReturnForbid_WhenAccessingOtherRecruiterId()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new RecruitersController(null!, null!, null!, null!, testUser);

        var result = await controller.GetQuotaHistory("recruiter_victim", 1, 10, CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task RecruitersController_GetTransactions_ShouldReturnForbid_WhenAccessingOtherRecruiterId()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new RecruitersController(null!, null!, null!, null!, testUser);

        var result = await controller.GetTransactions("recruiter_victim", null, null, null, 1, 10, CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task RecruitersController_DeductQuota_ShouldReturnForbid_WhenAccessingOtherRecruiterId()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new RecruitersController(null!, null!, null!, null!, testUser);

        var request = new DeductPostingQuotaCommand(JobId: 100, IsUrgent: false);
        var result = await controller.DeductQuota("recruiter_victim", request, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task PackagesController_GetRecruiterPurchases_ShouldReturnForbid_WhenRecruiterAccessesOtherPurchases()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new PackagesController(null!, null!, null!, null!, null!, testUser);

        var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "recruiter_me"),
            new Claim(ClaimTypes.Role, "RECRUITER")
        ], "TestAuth"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = userPrincipal }
        };

        var result = await controller.GetRecruiterPurchases("recruiter_victim", 1, 10, CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task PaymentsController_GetTransactionHistory_ShouldReturnForbid_WhenRecruiterAccessesOtherHistory()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me" };
        var controller = new PaymentsController(null!, null!, null!, null!, null!, testUser);

        var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "recruiter_me"),
            new Claim(ClaimTypes.Role, "RECRUITER")
        ], "TestAuth"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = userPrincipal }
        };

        var result = await controller.GetTransactionHistory("recruiter_victim", null, null, null, 1, 10, CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task PaymentsController_CancelPayment_ShouldThrowOwnershipRequired_WhenCancellingAnotherRecruitersOrder()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me", Role = "RECRUITER" };
        var repo = new FakePackagePurchaseRepository();
        repo.Items.Add(new RecruiterPackagePurchase
        {
            Id = 1,
            OrderCode = 99999,
            RecruiterId = "recruiter_victim",
            Status = PaymentStatus.Pending
        });

        var cancelHandler = new CancelPaymentHandler(repo, new FakeUnitOfWork(), testUser, new CancelPaymentValidator());
        var controller = new PaymentsController(null!, null!, cancelHandler, null!, null!, testUser);

        var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "recruiter_me"),
            new Claim(ClaimTypes.Role, "RECRUITER")
        ], "TestAuth"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = userPrincipal }
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => controller.CancelPayment(99999, CancellationToken.None));
        Assert.Equal(ErrorCode.PaymentOwnershipRequired, ex.ErrorCode);
    }

    [Fact]
    public async Task PaymentsController_GetPaymentStatus_ShouldThrowOwnershipRequired_WhenRecruiterAccessesOtherPaymentStatus()
    {
        var testUser = new TestCurrentUser { UserId = "recruiter_me", Role = "RECRUITER" };
        var repo = new FakePackagePurchaseRepository();
        repo.Items.Add(new RecruiterPackagePurchase
        {
            Id = 2,
            OrderCode = 88888,
            RecruiterId = "recruiter_victim",
            Status = PaymentStatus.Pending
        });

        var getStatusHandler = new GetPaymentStatusHandler(repo, testUser);
        var controller = new PaymentsController(null!, getStatusHandler, null!, null!, null!, testUser);

        var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "recruiter_me"),
            new Claim(ClaimTypes.Role, "RECRUITER")
        ], "TestAuth"));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = userPrincipal }
        };

        var ex = await Assert.ThrowsAsync<AppException>(() => controller.GetPaymentStatus(88888, CancellationToken.None));
        Assert.Equal(ErrorCode.PaymentOwnershipRequired, ex.ErrorCode);
    }
}
