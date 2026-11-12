using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateAddress;

public class UpdateAddressHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly GeocodeAddressHandler _geocodeHandler;

    public UpdateAddressHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        GeocodeAddressHandler geocodeHandler)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _geocodeHandler = geocodeHandler;
    }

    public async Task<Result<AddressDto>> HandleAsync(
        UpdateAddressCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (string.IsNullOrWhiteSpace(command.Address))
            return Result<AddressDto>.Failure("Vui lòng cung cấp địa chỉ hợp lệ.");

        var normalizedAddress = command.Address.Trim();
        if (normalizedAddress.Length > 255)
            return Result<AddressDto>.Failure("Địa chỉ không được vượt quá 255 ký tự.");

        double lat = command.Latitude ?? 0;
        double lng = command.Longitude ?? 0;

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
