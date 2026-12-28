using System.Text.Json.Serialization;

namespace StrideKit.Application.DTOs.Requests.Runs
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed class UpdateRunRequest : RunRequest
    {
        public required override int? ShoeId { get; init; }
    }
}
