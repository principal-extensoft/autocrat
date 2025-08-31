using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace ThirdPartyWeb.Auth
{
    internal class AuthRetryHandler : DelegatingHandler
    {
        private readonly TokenService _tokenService;
        private static readonly HttpRequestOptionsKey<bool> RetriedKey = new("ThirdPartyWeb.Retried401");

        public AuthRetryHandler(TokenService tokenService)
        {
            _tokenService = tokenService;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization is null)
            {
                var snap = await _tokenService.GetTokenAsync(cancellationToken);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", snap.Token);
            }

            var response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                var alreadyRetried = request.Options.TryGetValue(RetriedKey, out var retried) && retried;
                if (!alreadyRetried)
                {
                    response.Dispose();
                    request.Options.Set(RetriedKey, true);
                    var newSnap = await _tokenService.GetTokenAsync(cancellationToken, forceRefresh: true);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", newSnap.Token);
                    return await base.SendAsync(request, cancellationToken);
                }
            }

            return response;
        }
    }
}