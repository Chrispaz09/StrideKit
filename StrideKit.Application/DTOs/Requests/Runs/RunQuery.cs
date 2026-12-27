using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Application.DTOs.Requests.Runs
{
    public sealed class RunQuery
    {
        public DateTimeOffset? From { get; init; }
        public DateTimeOffset? To { get; init; }
        public int? ShoeId { get; init; }
        public ActivityType? ActivityType { get; init; }
        public int Page { get; init; } = 1;
        public int PageSize { get; init; } = 25;

        internal void Validate()
        {
            if (From >= To)
                throw new DomainValidationException("The start of the range must precede the end.");

            if (ShoeId <= 0)
                throw new DomainValidationException("A shoe ID must be positive.");

            if (ActivityType.HasValue && !Enum.IsDefined(ActivityType.Value))
                throw new DomainValidationException("Unknown activity type.");

            if (Page < 1 || PageSize is < 1 or > 100 || (Page - 1L) * PageSize > int.MaxValue)
                throw new DomainValidationException("Use a positive page, a page size of 1–100 and a supported offset.");
        }
    }
}
