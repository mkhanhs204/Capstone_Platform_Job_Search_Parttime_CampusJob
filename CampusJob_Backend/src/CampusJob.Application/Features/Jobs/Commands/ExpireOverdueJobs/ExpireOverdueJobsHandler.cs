using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs
{
    public class ExpireOverdueJobsHandler
    {
        private readonly IJobRepository _jobRepository;
        private readonly IUnitOfWork _unitOfWork;
        public ExpireOverdueJobsHandler(
            IJobRepository jobRepository,
            IUnitOfWork unitOfWork)
        {
            _jobRepository = jobRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>>HandleAsync (CancellationToken cancellationToken = default)
        {
            var nowUtc = DateTime.UtcNow;
            var overdueJobs = await _jobRepository.GetOverdueOpenJobsAsync(nowUtc, cancellationToken);

            if (overdueJobs.Count == 0)
                return Result<int>.Success(0);

            foreach (var job in overdueJobs)
            {
                if (job.Status == JobStatus.Open)
                {
                    job.Status = JobStatus.Expired;
                }
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<int>.Success(overdueJobs.Count);
        }
    }
}
