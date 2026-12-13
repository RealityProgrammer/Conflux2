using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Conflux.IntegrationTests.Infrastructure;

public sealed class TestResponseDropStartupFilter : IStartupFilter {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) {
        return app => {
            app.UseMiddleware<ResponseDropSimulatingMiddleware>();
            next(app);
        };
    }
}