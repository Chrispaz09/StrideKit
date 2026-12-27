using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrideKit.Application.DTOs.Requests.Shoes;
using StrideKit.Application.DTOs.Responses.Shoes;
using StrideKit.Application.Interfaces.Services;

namespace StrideKit.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/shoes")]
    public class ShoeController : ControllerBase
    {
        private readonly IShoeService _shoeService;

        public ShoeController(IShoeService shoeService)
        {
            _shoeService = shoeService;
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ShoeResponse>> GetShoe(int id, CancellationToken token)
        {
            var shoe = await _shoeService.GetShoeByIdAsync(id, token);

            return Ok(shoe);
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ShoeResponse>>> GetAll(CancellationToken token, [FromQuery] bool archived = false)
        {
            var shoes = await _shoeService.GetAllShoesAsync(archived, token);

            return Ok(shoes);
        }

        [HttpPost]
        public async Task<ActionResult<ShoeResponse>> CreateShoe(CreateShoeRequest request, CancellationToken token)
        {
            var createdShoe = await _shoeService.CreateShoeAsync(request, token);

            return CreatedAtAction(nameof(GetShoe), new { id = createdShoe.Id }, createdShoe);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<ShoeResponse>> UpdateShoe(int id, UpdateShoeRequest request, CancellationToken token)
        {
            var updateShoe = await _shoeService.UpdateShoeAsync(id, request, token);

            return Ok(updateShoe);
        }

        [HttpPatch("{id}/archive")]
        public async Task<IActionResult> ArchiveShoe(int id, CancellationToken token)
        {
            await _shoeService.ArchiveShoeAsync(id, token);

            return NoContent();
        }

        [HttpPatch("{id}/restore")]
        public async Task<IActionResult> RestoreShoe(int id, CancellationToken token)
        {
            await _shoeService.RestoreShoeAsync(id, token);

            return NoContent();
        }

        [HttpPatch("{id}/retire")]
        public async Task<IActionResult> RetireShoe(int id, CancellationToken token)
        {
            await _shoeService.RetireShoeAsync(id, token);

            return NoContent();
        }

        [HttpPatch("{id}/reactivate")]
        public async Task<IActionResult> ReactivateShoe(int id, CancellationToken token)
        {
            await _shoeService.ReactivateShoeAsync(id, token);

            return NoContent();
        }
    }
}
