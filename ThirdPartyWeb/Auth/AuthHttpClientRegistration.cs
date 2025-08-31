using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System;
using System.Net.Http;

namespace ThirdPartyWeb.Auth
{
    internal static class AuthHttpClientNames
    {
        public const string AuthApi = "AuthApi";
        public const string SecuredServiceApi = "SecuredServiceApi";
    }

    public static class AuthServiceCollectionExtensions
    {
        public static IServiceCollection AddAuthHttpClients(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<AuthApiOptions>()
                .Bind(configuration.GetSection("AuthApi"))
                .Validate(o => !string.IsNullOrWhiteSpace(o.TokenEndpoint), "TokenEndpoint required")
                .Validate(o => !string.IsNullOrWhiteSpace(o.ClientId), "ClientId required")
                .Validate(o => !string.IsNullOrWhiteSpace(o.ClientSecret), "ClientSecret required")
                .ValidateOnStart();

            services.AddOptions<SecuredServiceApiOptions>()
                .Bind(configuration.GetSection("SecuredServiceApi"))
                .Validate(o => !string.IsNullOrWhiteSpace(o.BaseUrl), "BaseUrl required")
                .ValidateOnStart();

            var retryPolicy = Policy<HttpResponseMessage>
                .Handle<HttpRequestException>()
                .OrResult(r => (int)r.StatusCode == 408 || (int)r.StatusCode >= 500)
                .WaitAndRetryAsync(3, attempt =>
                {
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(100, 400));
                    return TimeSpan.FromMilliseconds(Math.Pow(2, attempt) * 100) + jitter;
                });

            var circuitBreakerPolicy = Policy<HttpResponseMessage>
                .Handle<HttpRequestException>()
                .OrResult(r => (int)r.StatusCode >= 500)
                .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));

            var timeoutPolicy = Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(10));

            services.AddHttpClient(AuthHttpClientNames.AuthApi);
            services.AddTransient<AuthRetryHandler>();

            services.AddHttpClient(AuthHttpClientNames.SecuredServiceApi, (sp, client) =>
            {
                var opts = sp.GetRequiredService<IOptions<SecuredServiceApiOptions>>().Value;
                client.BaseAddress = new Uri(opts.BaseUrl);
            })
            .AddHttpMessageHandler<AuthRetryHandler>()
            .AddPolicyHandler(timeoutPolicy)
            .AddPolicyHandler(retryPolicy)
            .AddPolicyHandler(circuitBreakerPolicy);

            services.AddSingleton<TokenCache>();
            services.AddScoped<TokenService>();

            services.AddScoped<Services.SecuredServiceClient>();

            return services;
        }
    }

    internal class SecuredServiceApiOptions
    {
        public string BaseUrl { get; set; } = string.Empty;
    }
}
