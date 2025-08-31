using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using ThirdPartyWeb.Models;
using ThirdPartyWeb.Auth;
using System.Text.Json;
using System.Text;
using System.Threading.Tasks;
using System;
using Microsoft.Extensions.Logging;

namespace ThirdPartyWeb.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly TokenService _tokenService;
        private readonly AuthApiOptions _options;

        public HomeController(ILogger<HomeController> logger, TokenService tokenService, Microsoft.Extensions.Options.IOptions<AuthApiOptions> opts)
        {
            _logger = logger;
            _tokenService = tokenService;
            _options = opts.Value;
        }

        public IActionResult Index() => View();

        [HttpGet("/token-info")]
        public async Task<IActionResult> TokenInfo(bool refresh = false, bool passive = false)
        {
            try
            {
                TokenSnapshot snapshot;
                if (refresh)
                {
                    snapshot = await _tokenService.GetTokenAsync(forceRefresh: true);
                }
                else if (passive)
                {
                    snapshot = await _tokenService.PeekTokenSnapshotAsync();
                }
                else
                {
                    snapshot = await _tokenService.GetTokenAsync();
                }

                if (!snapshot.HasToken)
                {
                    return Json(new { hasToken = false, token = string.Empty, expiresUtc = (string)null, remainingSeconds = 0d, thresholds = GetThresholds() });
                }

                // Decode header/payload (safe try pattern, no null usage for logic)
                string headerJson = string.Empty;
                string payloadJson = string.Empty;
                var parts = snapshot.Token.Split('.');
                if (parts.Length >= 2)
                {
                    TryBase64Url(parts[0], out headerJson);
                    if (TryBase64Url(parts[1], out payloadJson))
                    {
                        // no further logic needed; exp already determined earlier
                    }
                }

                var remaining = snapshot.Remaining;
                return Json(new
                {
                    hasToken = true,
                    token = snapshot.Token,
                    header = headerJson,
                    payload = payloadJson,
                    expiresUtc = snapshot.ExpiresAt == DateTimeOffset.MinValue ? null : snapshot.ExpiresAt.ToString("u"),
                    expiresTicks = snapshot.ExpiresAt == DateTimeOffset.MinValue ? (long?)null : snapshot.ExpiresAt.UtcTicks,
                    remaining = remaining.ToString(),
                    remainingSeconds = Math.Max(0, remaining.TotalSeconds),
                    refreshed = refresh,
                    passive,
                    thresholds = GetThresholds()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to obtain token");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        private object GetThresholds() => new { _options.GreenThresholdSeconds, _options.RedThresholdSeconds, _options.IntensifyYellowSeconds, _options.PanicSeconds };

        private static bool TryBase64Url(string segment, out string decoded)
        {
            decoded = string.Empty;
            try
            {
                string s = segment.Replace('-', '+').Replace('_', '/');
                switch (s.Length % 4)
                {
                    case 2: s += "=="; break;
                    case 3: s += "="; break;
                }
                var bytes = Convert.FromBase64String(s);
                decoded = Encoding.UTF8.GetString(bytes);
                return true;
            }
            catch { return false; }
        }

        public IActionResult Privacy() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
