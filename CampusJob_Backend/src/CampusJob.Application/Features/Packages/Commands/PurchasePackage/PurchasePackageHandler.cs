using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Packages.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Packages.Commands.PurchasePackage;

public class PurchasePackageHandler
{
    private readonly IPackageRepository _packageRepository;
    private readonly IPackagePurchaseRepository _purchaseRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly PurchasePackageValidator _validator;
    private readonly PaymentRedirectOptions _redirects;

    public PurchasePackageHandler(
        IPackageRepository packageRepository,
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository,
        IPaymentGateway paymentGateway,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        PurchasePackageValidator validator,
        PaymentRedirectOptions? redirects = null)
    {
        _packageRepository = packageRepository;
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
        _paymentGateway = paymentGateway;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _validator = validator;
        _redirects = redirects ?? new PaymentRedirectOptions();
    }

    public async Task<Result<PurchasePackageResponseDto>> HandleAsync(
        PurchasePackageCommand command,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(currentUserId))
        {
            throw new AppException(ErrorCode.AuthenticationRequired);
        }

        _validator.Validate(command);

        var recruiterExists = await _recruiterRepository.ExistsAsync(currentUserId, cancellationToken);
        if (!recruiterExists)
        {
            throw new AppException(ErrorCode.RecruiterNotFound);
        }

        var package = await _packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null)
        {
            throw new AppException(ErrorCode.PackageNotFound);
        }
        if (!package.IsActive)
        {
            throw new AppException(ErrorCode.PackageInactive);
        }

        // Generate unique OrderCode (safe timestamp based code)
        long orderCode;
        do
        {
            orderCode = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        } while (await _purchaseRepository.ExistsOrderCodeAsync(orderCode, cancellationToken));

        var returnUrl = !string.IsNullOrWhiteSpace(command.ReturnUrl)
            ? command.ReturnUrl
            : _redirects.SuccessUrl;
        var cancelUrl = !string.IsNullOrWhiteSpace(command.CancelUrl)
            ? command.CancelUrl
            : _redirects.CancelUrl;

        var paymentLink = await _paymentGateway.CreatePaymentLinkAsync(
            orderCode,
            new Money(package.Price, "VND"),
            $"Mua goi {package.Name}",
            returnUrl,
            cancelUrl,
            cancellationToken);

        var purchase = new RecruiterPackagePurchase
        {
            RecruiterId = currentUserId,
            PackageId = package.Id,
            OrderCode = orderCode,
            Status = PaymentStatus.Pending,
            PricePaid = package.Price,
            PurchasedAtUtc = DateTime.UtcNow
        };

        await _purchaseRepository.AddAsync(purchase, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var responseDto = new PurchasePackageResponseDto(
            purchase.Id,
            purchase.RecruiterId,
            package.Id,
            package.Name,
            purchase.OrderCode,
            purchase.PricePaid,
            purchase.Status.ToString().ToUpperInvariant(),
            paymentLink.CheckoutUrl,
            paymentLink.QrCode,
            purchase.PurchasedAtUtc,
            package.NormalPostLimit,
            package.UrgentPostLimit
        );

        return Result<PurchasePackageResponseDto>.Success(responseDto);
    }
}
