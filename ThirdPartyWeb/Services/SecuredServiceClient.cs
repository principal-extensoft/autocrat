namespace ThirdPartyWeb.Services
{
    using ThirdPartyWeb.Auth;
    using System.Text.Json;
    using System.Net.Http;
    using System.Threading.Tasks;
    using System.Collections.Generic;

    public class SecuredServiceClient
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

        public SecuredServiceClient(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        private HttpClient CreateClient() => _httpClientFactory.CreateClient(AuthHttpClientNames.SecuredServiceApi);

        public async Task<T> GetAsync<T>(string path)
        {
            var client = CreateClient();
            using var resp = await client.GetAsync(path);
            if (!resp.IsSuccessStatusCode)
            {
                return default;
            }
            var stream = await resp.Content.ReadAsStreamAsync();
            return await JsonSerializer.DeserializeAsync<T>(stream, JsonOpts);
        }

        public Task<object> PingAsync() => GetAsync<object>("/secure/ping");

        public Task<List<Dictionary<string, object>>> GetUSStatesAsync() => GetAsync<List<Dictionary<string, object>>>("/api/us-states");
        public Task<List<Dictionary<string, object>>> GetWorldCountriesAsync() => GetAsync<List<Dictionary<string, object>>>("/api/world-countries");
        public Task<List<Dictionary<string, object>>> GetWorldLanguagesAsync() => GetAsync<List<Dictionary<string, object>>>("/api/world-languages");
        public Task<List<Dictionary<string, object>>> GetRainbowColorsAsync() => GetAsync<List<Dictionary<string, object>>>("/api/rainbow-colors");
    }
}
