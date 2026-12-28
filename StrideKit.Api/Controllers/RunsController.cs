using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Application.DTOs.Responses.Runs;
using StrideKit.Application.Interfaces.Services;

namespace StrideKit.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/runs")]
    public sealed class RunsController : ControllerBase
    {
        private readonly IRunService _runService;

        public RunsController(IRunService runService)
        {
            _runService = runService;
        }

        [HttpGet]
        public async Task<ActionResult<RunListResponse>> GetAll([FromQuery(Name = "")] RunQuery query, CancellationToken token)
        {
            // Standard query binding can silently supply a local offset when the caller omits it.
            foreach (var key in new[] { "from", "to" })
            {
                if (Request.Query.TryGetValue(key, out var value) && !RunTimestampConverter.TryParse(value, out _))
                    ModelState.AddModelError(key, RunTimestampConverter.Error);
            }
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            return Ok(await _runService.GetAllRunsAsync(query, token));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<RunResponse>> GetRun(int id, CancellationToken token)
        {
            return Ok(await _runService.GetRunByIdAsync(id, token));
        }

        [HttpPost]
        public async Task<ActionResult<RunResponse>> CreateRun(CreateRunRequest request, CancellationToken token)
        {
            var run = await _runService.CreateRunAsync(request, token);
            return CreatedAtAction(nameof(GetRun), new { id = run.Id }, run);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<RunResponse>> UpdateRun(int id, UpdateRunRequest request, CancellationToken token)
        {
            return Ok(await _runService.UpdateRunAsync(id, request, token));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRun(int id, CancellationToken token)
        {
            await _runService.DeleteRunAsync(id, token);
            return NoContent();
        }
    }
}
