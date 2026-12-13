using Microsoft.AspNetCore.Http;

namespace Conflux.IntegrationTests.Infrastructure;

public sealed class ResponseDropSimulatingMiddleware(RequestDelegate next) {
    public const string HeaderName = "X-Test-Drop-Response";
    
    public async Task InvokeAsync(HttpContext context) {
        await next(context);

        if (context.Request.Headers.ContainsKey(HeaderName)) {
            // terminate the connection after handler execution, should cause no response to be returned
            context.Abort();
        }
    }
}