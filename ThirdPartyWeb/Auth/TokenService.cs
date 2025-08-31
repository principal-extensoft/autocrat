using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;

namespace ThirdPartyWeb.Auth
{
    public readonly struct TokenSnapshot
    {
        public string Token { get; }
        public DateTimeOffset ExpiresAt { get; }
        public bool HasToken => Token.Length > 0;
        public TimeSpan Remaining => HasToken ? ExpiresAt - DateTimeOffset.UtcNow : TimeSpan.Zero;
        public bool IsExpired => !HasToken || Remaining <= TimeSpan.Zero;
        public TokenSnapshot(string token, DateTimeOffset expiresAt)
        {
            Token = token ?? string.Empty;
            ExpiresAt = expiresAt;
        }
        public static TokenSnapshot Empty => new(string.Empty, DateTimeOffset.MinValue);
    }

    public class TokenService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly AuthApiOptions _options;
        private readonly TokenCache _cache;

        public TokenService(IHttpClientFactory httpClientFactory, IOptions<AuthApiOptions> options, TokenCache cache)
        {
            _httpClientFactory = httpClientFactory;
            _options = options.Value;
            _cache = cache;
        }

        public async Task<TokenSnapshot> GetTokenAsync(CancellationToken ct = default, bool forceRefresh = false)
        {
            if (!forceRefresh && _cache.IsValid(_options.ProactiveRefreshSeconds))
            {
                return new TokenSnapshot(_cache.Token, _cache.ExpiresAt);
            }
            if (forceRefresh || !_cache.IsValid(_options.ProactiveRefreshSeconds))
            {
                await RefreshAsync(ct);
            }
            return new TokenSnapshot(_cache.Token, _cache.ExpiresAt);
        }

        public Task<TokenSnapshot> PeekTokenSnapshotAsync()
        {
            if (!_cache.HasToken)
                return Task.FromResult(TokenSnapshot.Empty);
            return Task.FromResult(new TokenSnapshot(_cache.Token, _cache.ExpiresAt));
        }

        private async Task RefreshAsync(CancellationToken ct)
        {
            var client = _httpClientFactory.CreateClient(AuthHttpClientNames.AuthApi);
            using var req = new HttpRequestMessage(HttpMethod.Post, _options.TokenEndpoint);
            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

            var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Token request failed: {resp.StatusCode}");
            }

            var jsonPayload = await resp.Content.ReadAsStringAsync(ct);
            var doc = System.Text.Json.JsonDocument.Parse(jsonPayload);
            var token = doc.RootElement.GetProperty("access_token").GetString() ?? string.Empty;
            var expiresInSeconds = doc.RootElement.TryGetProperty("expires_in", out var expInProp) && expInProp.TryGetInt32(out var tmp) ? tmp : 300;
            var jwtExp = TryDecodeExp(token, out var expFromJwt) ? expFromJwt : DateTimeOffset.UtcNow.AddSeconds(expiresInSeconds);
            _cache.Set(token, jwtExp);
        }

        private static bool TryDecodeExp(string jwt, out DateTimeOffset expiresAt)
        {
            expiresAt = DateTimeOffset.MinValue;
            try
            {
                var parts = jwt.Split('.');
                if (parts.Length < 2) return false;
                if (!TryBase64UrlDecode(parts[1], out var json)) return false;
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("exp", out var expElem) && expElem.ValueKind == System.Text.Json.JsonValueKind.Number)
                {
                    expiresAt = DateTimeOffset.FromUnixTimeSeconds(expElem.GetInt64()).ToUniversalTime();
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool TryBase64UrlDecode(string segment, out string result)
        {
            result = string.Empty;
            try
            {
                string s = segment.Replace('-', '+').Replace('_', '/');
                switch (s.Length % 4)
                {
                    case 2: s += "=="; break;
                    case 3: s += "="; break;
                }
                var bytes = Convert.FromBase64String(s);
                result = Encoding.UTF8.GetString(bytes);
                return true;
            }
            catch { return false; }
        }
    }
}
