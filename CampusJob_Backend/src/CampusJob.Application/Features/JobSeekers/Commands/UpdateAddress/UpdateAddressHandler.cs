using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.Commands.ReverseGeocode;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;

public class UpdateAddressHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly GeocodeAddressHandler _geocodeHandler;
    private readonly ReverseGeocodeHandler? _reverseGeocodeHandler;

    public UpdateAddressHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        GeocodeAddressHandler geocodeHandler,
        ReverseGeocodeHandler? reverseGeocodeHandler = null)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _geocodeHandler = geocodeHandler;
        _reverseGeocodeHandler = reverseGeocodeHandler;
    }

    public async Task<Result<AddressDto>> HandleAsync(
        UpdateAddressCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (command.Latitude.HasValue != command.Longitude.HasValue)
            return Result<AddressDto>.Failure("Vui lòng cung cấp đầy đủ cả vĩ độ và kinh độ.");

        if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            var rawLat = command.Latitude.Value;
            var rawLng = command.Longitude.Value;
            if (double.IsNaN(rawLat) || double.IsInfinity(rawLat) || rawLat is < -90 or > 90 ||
                double.IsNaN(rawLng) || double.IsInfinity(rawLng) || rawLng is < -180 or > 180)
            {
                return Result<AddressDto>.Failure("Tọa độ địa lý không hợp lệ.");
            }
        }

        double lat = command.Latitude ?? 0;
        double lng = command.Longitude ?? 0;

        var normalizedAddress = command.Address?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedAddress) && (lat != 0 || lng != 0) && _reverseGeocodeHandler is not null)
        {
            try
            {
                var reverseRes = await _reverseGeocodeHandler.HandleAsync(
                    new ReverseGeocodeCommand(lat, lng),
                    cancellationToken);
                if (reverseRes.IsSuccess && !string.IsNullOrWhiteSpace(reverseRes.Value?.FormattedAddress))
                {
                    normalizedAddress = reverseRes.Value.FormattedAddress.Trim();
                    if (normalizedAddress.Length > 255)
                        normalizedAddress = normalizedAddress[..255];
                }
            }
            catch
            {
                // Ignore reverse-geocode failure and fall through to address validation below
            }
        }

        if (string.IsNullOrWhiteSpace(normalizedAddress))
            return Result<AddressDto>.Failure("Vui lòng cung cấp địa chỉ hợp lệ.");

        if (normalizedAddress.Length > 255)
            return Result<AddressDto>.Failure("Địa chỉ không được vượt quá 255 ký tự.");

        // Nếu client chưa cung cấp tọa độ thì gọi geocoding tự động
        if (lat == 0 && lng == 0)
        {
            try
            {
                var geocodeRes = await _geocodeHandler.HandleAsync(new GeocodeAddressCommand(normalizedAddress), cancellationToken);
                if (geocodeRes.IsSuccess && geocodeRes.Value != null)
                {
                    lat = geocodeRes.Value.Latitude;
                    lng = geocodeRes.Value.Longitude;
                }
            }
            catch
            {
                // Fallback nếu dịch vụ bản đồ tạm thời không khả dụng: Hà Nội
                lat = 21.0278;
                lng = 105.8342;
            }
        }

        if (lat == 0 && lng == 0)
        {
            lat = 21.0278;
            lng = 105.8342;
        }

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker == null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // SRID 4326: X = Longitude, Y = Latitude trong NetTopologySuite
        var point = new Point(lng, lat) { SRID = 4326 };
        jobSeeker.Address = normalizedAddress;
        jobSeeker.Location = point;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<AddressDto>.Success(new AddressDto(jobSeeker.Address, lat, lng));
    }
}
