namespace AuthApi
{
    using System;
    using System.Collections.Generic;
    using System.IdentityModel.Tokens.Jwt;
    using System.Linq;
    using System.Security.Claims;
    using System.Text;
    using Microsoft.AspNetCore.Authentication.JwtBearer;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.IdentityModel.Tokens;

    public class Program
    {
        public static SymmetricSecurityKey SigningKey = null!; // Exposed for controller use
        public static string Issuer = string.Empty;
        public static string Audience = string.Empty;
        public static int AccessTokenMinutes;
        private const string SessionPrefix = "session:";
        private static readonly string[] Phonetic = new[]
        {
            "alpha","bravo","charlie","delta","echo","foxtrot","golf","hotel","india","juliett","kilo","lima","mike","november","oscar","papa","quebec","romeo","sierra","tango","uniform","victor","whiskey","xray","yankee","zulu"
        };

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllersWithViews();
            builder.Services.AddMemoryCache();

            var jwtSection = builder.Configuration.GetSection("Jwt");
            var key = jwtSection["Key"]!;
            Issuer = jwtSection["Issuer"]!;
            Audience = jwtSection["Audience"]!;
            AccessTokenMinutes = int.Parse(jwtSection["AccessTokenMinutes"]!);
            SigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = Issuer,
                    ValidAudience = Audience,
                    IssuerSigningKey = SigningKey,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

            var app = builder.Build();

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            // API endpoint to enumerate sessions (summary)
            app.MapGet("/api/sessions", (IMemoryCache cache) =>
            {
                var sessions = GetAllSessions(cache)
                    .Select(s => new {
                        s.ClientId,
                        s.Moniker,
                        s.SessionId,
                        roles = s.Roles,
                        tokenCount = s.Tokens.Count
                    });
                return Results.Json(sessions);
            });

            // Detailed session tokens ( with claims )
            app.MapGet("/api/sessions/{clientId}/{moniker}", (string clientId, string moniker, IMemoryCache cache) =>
            {
                var key = $"{SessionPrefix}{clientId}:{moniker}";
                if (!cache.TryGetValue(key, out ClientSession session) || session == null)
                {
                    return Results.NotFound();
                }
                var list = session.Tokens.Select(t => new
                {
                    token = t,
                    claims = new JwtSecurityTokenHandler().ReadJwtToken(t).Claims
                        .GroupBy(c => c.Type)
                        .ToDictionary(g => g.Key, g => g.Select(x => x.Value).ToArray())
                });
                return Results.Json(new { session.ClientId, session.Moniker, session.SessionId, session.Roles, tokens = list });
            });

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.Run();
        }

        private static IEnumerable<ClientSession> GetAllSessions(IMemoryCache cache)
        {
            if (cache.TryGetValue("session_keys", out HashSet<string> keys) && keys != null)
            {
                foreach (var key in keys)
                {
                    if (cache.TryGetValue(key, out ClientSession session) && session != null)
                    {
                        yield return session;
                    }
                }
            }
        }

        internal static string CreateToken(string clientId, string moniker = null, IEnumerable<string> roles = null, IMemoryCache cache = null)
        {
            // Determine session key (stable per client+moniker) so we can append new tokens to same session
            var cacheKey = $"{SessionPrefix}{clientId}:{moniker}";
            var sessionId = Guid.NewGuid().ToString("n");
            var roleList = roles?.ToList() ?? new List<string>();
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, clientId),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim("client_id", clientId),
                new Claim("session_id", sessionId)
            };
            if (!string.IsNullOrWhiteSpace(moniker)) claims.Add(new Claim("moniker", moniker));
            foreach (var r in roleList) claims.Add(new Claim(ClaimTypes.Role, r));

            // sequence index based on existing token count in session (0-based)
            int sequenceIndex = 0;
            ClientSession session = null;
            if (cache != null)
            {
                var sessionKeys = cache.GetOrCreate("session_keys", e => new HashSet<string>());
                sessionKeys.Add(cacheKey);
                cache.Set("session_keys", sessionKeys);
                session = cache.GetOrCreate(cacheKey, entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(AccessTokenMinutes * 10);
                    return new ClientSession
                    {
                        ClientId = clientId,
                        Moniker = moniker,
                        Roles = roleList,
                        SessionId = sessionId,
                        Tokens = new List<string>()
                    };
                });
                sequenceIndex = session!.Tokens.Count;
            }

            string phonetic = sequenceIndex < Phonetic.Length ? Phonetic[sequenceIndex] : $"token-{sequenceIndex}";
            claims.Add(new Claim("token-index", phonetic));

            var creds = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(Issuer, Audience, claims, expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes), signingCredentials: creds);
            var serialized = new JwtSecurityTokenHandler().WriteToken(token);

            if (cache != null)
            {
                // update session tokens list with new token
                session!.Tokens.Add(serialized);
                cache.Set(cacheKey, session);
            }

            return serialized;
        }

        internal record ClientConfig(string ClientId, string Secret, string Moniker, string[] Roles);
        internal class ClientSession
        {
            public string ClientId { get; set; } = string.Empty;
            public string Moniker { get; set; }
            public string SessionId { get; set; } = string.Empty;
            public List<string> Tokens { get; set; } = new();
            public IEnumerable<string> Roles { get; set; } = Enumerable.Empty<string>();
        }
    }
}
