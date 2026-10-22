using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus
{
    public class UpdateAIModerationPolicyStatusHandler
    {
        private readonly IAIModerationPolicyRepository _policyRepository;
        private readonly IUserAccountRepository _userAccountRepository;
        private readonly ICurrentUser _currentUser;
        private readonly IUnitOfWork _unitOfWork;
        private readonly UpdateAIModerationPolicyStatusValidator _validator;

        public UpdateAIModerationPolicyStatusHandler(
            IAIModerationPolicyRepository policyRepository,
            IUserAccountRepository userAccountRepository,
            ICurrentUser currentUser,
            IUnitOfWork unitOfWork,
            UpdateAIModerationPolicyStatusValidator validator)
        {
            _policyRepository = policyRepository;
            _userAccountRepository = userAccountRepository;
            _currentUser = currentUser;
            _unitOfWork = unitOfWork;
            _validator = validator;
        }

        public async Task<Result> HandleAsync(
            UpdateAIModerationPolicyStatusCommand command,
            CancellationToken cancellationToken = default)
        {
            // 1. Kiểm tra người gọi đã đăng nhập.
            var userId = _currentUser.UserId;

            if (!_currentUser.IsAuthenticated ||
                string.IsNullOrWhiteSpace(userId))
            {
                throw new ForbiddenException();
            }

            // 2. Chỉ cho phép ADMIN đang Active bật/tắt policy.
            var access = await _userAccountRepository.GetAccessAsync(
                userId,
                cancellationToken);

            if (access == null ||
                access.Status != AccountStatus.Active ||
                !string.Equals(
                    access.Role,
                    "ADMIN",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ForbiddenException();
            }

            // 3. Kiểm tra dữ liệu đầu vào.
            _validator.Validate(command);

            // 4. Lấy policy cần thay đổi trạng thái.
            var policy = await _policyRepository.GetForUpdateAsync(
                command.Id,
                cancellationToken);

            if (policy == null)
            {
                throw new NotFoundException(
                    "Không tìm thấy chính sách kiểm duyệt AI.");
            }

            // Validator đã kiểm tra IsActive không phải null.
            var requestedStatus = command.IsActive!.Value;

            // 5. Nếu trạng thái đã đúng thì trả thành công.
            if (policy.IsActive == requestedStatus)
            {
                return Result.Success();
            }

            // 6. Cập nhật trạng thái và thời gian sửa.
            policy.IsActive = requestedStatus;
            policy.UpdatedAtUtc = DateTime.UtcNow;

            // 7. Lưu thay đổi.
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success();
        }
    }
}
