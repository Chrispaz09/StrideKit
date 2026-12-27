using System.Text.Json.Serialization;

namespace StrideKit.Application.DTOs.Requests.Runs
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed class CreateRunRequest : RunRequest
    {
        public override int? ShoeId { get; init; }
    }
}
