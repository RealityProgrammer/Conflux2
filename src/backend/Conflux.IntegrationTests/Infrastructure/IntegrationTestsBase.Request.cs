namespace Conflux.IntegrationTests.Infrastructure;

partial class IntegrationTestsBase {
    protected static async Task SetAntiforgeryToken(HttpClient client) {
        if (client.DefaultRequestHeaders.Contains("X-CSRF-TOKEN")) {
            return;
        }
        
        using var response = await client.GetAsync("api/csrf/token");
        
        var container = GetCookieContainer(client);
        var csrfCookie = container.GetCookies(client.BaseAddress!)["XSRF-TOKEN"];
        csrfCookie.Should().NotBeNull();
        
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrfCookie.Value);
    }

    protected static void RemoveAntiforgeryToken(HttpClient client) {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
    }

    protected static void RemoveAntiforgeryToken(IEnumerable<HttpClient> clients) {
        foreach (var client in clients) {
            RemoveAntiforgeryToken(client);
        }
    }
    
    protected static void SetIdempotencyKey(HttpRequestMessage request, string? value = null) {
        request.Headers.Add("Idempotency-Key", value ?? Guid.NewGuid().ToString());
    }
    
    protected static void SetIdempotencyKey(MultipartFormDataContent request, string? value = null) {
        request.Headers.Add("Idempotency-Key", value ?? Guid.NewGuid().ToString());
    }
}