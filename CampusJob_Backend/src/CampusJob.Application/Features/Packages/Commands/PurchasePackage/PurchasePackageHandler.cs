using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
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
    private readonly PurchasePackageValidator _validator;

    public PurchasePackageHandler(
        IPackageRepository packageRepository,
        IPackagePurchaseRepository purchaseRepository,
        IRecruiterRepository recruiterRepository,
        IPaymentGateway paymentGateway,
        IUnitOfWork unitOfWork,
        PurchasePackageValidator validator)
    {
        _packageRepository = packageRepository;
        _purchaseRepository = purchaseRepository;
        _recruiterRepository = recruiterRepository;
        _paymentGateway = paymentGateway;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<PurchasePackageResponseDto>> HandleAsync(
        PurchasePackageCommand command,
        CancellationToken cancellationToken = default)
    {
        _validator.Validate(command);

        var recruiterExists = await _recruiterRepository.ExistsAsync(command.RecruiterId, cancellationToken);
        if (!recruiterExists)
            return Result<PurchasePackageResponseDto>.Failure($"Recruiter '{command.RecruiterId}' was not found.");

        var package = await _packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null || !package.IsActive)
            return Result<PurchasePackageResponseDto>.Failure($"Package '{command.PackageId}' is not active or does not exist.");

        // Generate unique OrderCode (safe timestamp based code)
        long orderCode;
        do
        {
            orderCode = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        } while (await _purchaseRepository.ExistsOrderCodeAsync(orderCode, cancellationToken));

        var returnUrl = !string.IsNullOrWhiteSpace(command.ReturnUrl)
            ? command.ReturnUrl
            : "https://campusjob.vn/payment/success";
        var cancelUrl = !string.IsNullOrWhiteSpace(command.CancelUrl)
            ? command.CancelUrl
            : "https://campusjob.vn/payment/cancel";

        var paymentLink = await _paymentGateway.CreatePaymentLinkAsync(
            orderCode,
            new Money(package.Price, "VND"),
            $"Mua goi {package.Name}",
            returnUrl,
            cancelUrl,
            cancellationToken);

        var purchase = new RecruiterPackagePurchase
        {
            RecruiterId = command.RecruiterId,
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
            package.UrgentPostLimit,
            package.DurationDays
        );

        return Result<PurchasePackageResponseDto>.Success(responseDto);
    }
}
