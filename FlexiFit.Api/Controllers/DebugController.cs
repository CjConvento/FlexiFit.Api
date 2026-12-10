using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FlexiFit.Api.Extensions;

namespace FlexiFit.Api.Controllers
{
    /// <summary>
    /// DEV-ONLY diagnostics controller.
    /// The actions return 404 unless IWebHostEnvironment.IsDevelopment() is true,
    /// so these routes are physically unreachable on staging/production builds.
    /// </summary>

    // Tanging ang naka-login na Admin lamang ang pwedeng makapasok dito
    [Authorize(Roles = "ADMIN")]
    [ApiController]
    [Route("api/dev")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class DebugController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<DebugController> _logger;

        public DebugController(
            IConfiguration config,
            IWebHostEnvironment env,
            ILogger<DebugController> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
        }

        [HttpGet("scrape-token")]
        public IActionResult GetDevToken()
        {
            // Audit: log every use of this endpoint so if it's ever hit in an
            // unexpected environment (or by an unexpected admin), we'll see it.
            _logger.LogWarning(
                "Dev token endpoint hit by UserId={UserId} at {Path}",
                User.GetUserId()?.ToString() ?? "(unknown)",
                Request.Path.Value);

            // Check if the environment is development; if not, return 404 to prevent access in production.
            if (!_env.IsDevelopment())
                return NotFound();

            // Pagkuha ng token kung ito ay galing sa Authorization Header (Bearer Token)
            var authHeader = Request.Headers.Authorization.ToString();
            string? token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authHeader["Bearer ".Length..].Trim()
                : null;

            // Kung gumagamit ng HttpOnly Cookies, dito naman ito kukunin:
            if (string.IsNullOrEmpty(token) && Request.Cookies.TryGetValue(".AspNetCore.Cookies", out var cookieToken))
            {
                token = cookieToken;
            }

            if (string.IsNullOrEmpty(token))
            {
                return BadRequest(new { message = "Naka-login ka pero hindi mahanap ang token sa request." });
            }

            return Ok(new { token = token });
        }

        [HttpGet("appwrite-check")]
        public IActionResult CheckAppwrite()
        {
            // Check if the environment is development; if not, return 404 to prevent access in production.
            if (!_env.IsDevelopment())
                return NotFound();

            var endpoint = _config["StorageSettings:Appwrite:Endpoint"];
            var projectId = _config["StorageSettings:Appwrite:ProjectId"];
            var apiKey = _config["StorageSettings:Appwrite:ApiKey"];

            return Ok(new
            {
                endpoint = endpoint ?? "(MISSING)",
                projectId = projectId ?? "(MISSING)",
                hasApiKey = !string.IsNullOrEmpty(apiKey),
                apiKeyLength = apiKey?.Length ?? 0,

                // List of all Appwrite-related config keys
                allConfigKeys = _config.AsEnumerable()
                    .Where(kv => kv.Key.Contains("Appwrite", StringComparison.OrdinalIgnoreCase))
                    .Select(kv => kv.Key)
                    .ToList()
            });
        }
    }
}
