using FlexiFit.Api.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FlexiFit.Api.Extensions;
using System.Security.Claims;
using FlexiFit.Api.Dtos;
using FlexiFit.Api.Services;
using Npgsql;

namespace FlexiFit.Api.Controllers
{
    [ApiController]
    [Route("api/profile")]
    [Authorize]
    public class ProfileStatusController : ControllerBase
    {
        private readonly ProfileService _profileService;

        public ProfileStatusController(
            ProfileService profileService)
        {
            _profileService = profileService;
        }

        [HttpGet("status")]
        public async Task<IActionResult> Status(CancellationToken ct)
        {
            // 1. Extract Claim gamit ang bagong Extension Method
            var userId = User.GetUserId();
            
            if (userId == null)
            return Unauthorized(new OperationResultDto { Success = false, Message = "Missing or invalid token claims." });

            // 2. Delegate to Service
            var status = await _profileService.GetProfileStatusAsync(userId.Value.ToString(), ct);

            // 3. Handle Result
            if (!status.UserExists)
                return NotFound(new OperationResultDto { Success = false, Message = "User not found." });

            return Ok(new ProfileStatusResponse
            {
                FirebaseUid = userId.Value.ToString(),
                IsProfileCompleted = status.IsProfileCompleted
            });
        }
    }
}