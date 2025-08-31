namespace ThirdPartyWeb.Auth
{
    // Configuration binding target for the Auth API token endpoint and client credentials
    public class AuthApiOptions
    {
        public string TokenEndpoint { get; set; } = string.Empty;
        public string ClientId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;

        // Stoplight thresholds (seconds remaining)
        public int GreenThresholdSeconds { get; set; } = 90; // > this => green
        public int RedThresholdSeconds { get; set; } = 30;   // <= this => red
        public int IntensifyYellowSeconds { get; set; } = 10; // last N seconds of yellow flash
        public bool PassiveBackgroundRefresh { get; set; } = true; // if true background status calls never refresh token
        public int ProactiveRefreshSeconds { get; set; } = 30; // refresh when remaining less than this
        public int PanicSeconds { get; set; } = 5; // final seconds before red in which pulse speed triples
    }
}