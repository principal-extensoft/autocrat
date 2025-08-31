using System.Text;
using Microsoft.AspNetCore.Mvc;
using AuthApi;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuthApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        public AuthController(IConfiguration config, IMemoryCache cache)
        {
            _config = config;
            _cache = cache;
        }

        [HttpPost("token")]
        public IActionResult Token()
        {
            if (!Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                return Unauthorized();
            }
            var header = authHeader.ToString();
            if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized();
            }
            try
            {
                var b64 = header.Substring("Basic ".Length).Trim();
                var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                var parts = decoded.Split(':', 2);
                if (parts.Length != 2) return Unauthorized();
                var clientId = parts[0];
                var secret = parts[1];
                var approved = _config.GetSection("ApprovedClients").Get<List<Program.ClientConfig>>() ?? new();
                var match = approved.FirstOrDefault(c => c.ClientId == clientId && c.Secret == secret);
                if (match == null) return Unauthorized();

                var token = Program.CreateToken(clientId, match.Moniker, match.Roles ?? Array.Empty<string>(), _cache);
                return Ok(new
                {
                    access_token = token,
                    token_type = "Bearer",
                    expires_in = Program.AccessTokenMinutes * 60
                });
            }
            catch
            {
                return Unauthorized();
            }
        }
    }
}
