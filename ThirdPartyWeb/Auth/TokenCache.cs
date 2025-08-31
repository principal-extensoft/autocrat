using System;

namespace ThirdPartyWeb.Auth
{
    public class TokenCache
    {
        public string Token { get; private set; } = string.Empty; // empty means no token
        public DateTimeOffset ExpiresAt { get; private set; } = DateTimeOffset.MinValue;

        public bool HasToken => Token.Length > 0;
        public TimeSpan Remaining => HasToken ? ExpiresAt - DateTimeOffset.UtcNow : TimeSpan.Zero;
        public bool IsExpired => !HasToken || ExpiresAt <= DateTimeOffset.UtcNow;
        public bool NeedsProactiveRefresh(int thresholdSeconds) => HasToken && Remaining.TotalSeconds <= thresholdSeconds;

        public bool IsValid(int proactiveThresholdSeconds) => HasToken && !NeedsProactiveRefresh(proactiveThresholdSeconds) && !IsExpired;

        public void Set(string token, DateTimeOffset expiresAt)
        {
            Token = token ?? string.Empty;
            ExpiresAt = expiresAt;
        }

        public void Clear()
        {
            Token = string.Empty;
            ExpiresAt = DateTimeOffset.MinValue;
        }
    }
}
