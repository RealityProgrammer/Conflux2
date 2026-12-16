using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Conflux.WebApi.Filters;

internal sealed class AntiforgeryResponseFilter : IAlwaysRunResultFilter {
    public void OnResultExecuting(ResultExecutingContext context) {
        if (context.Result is IAntiforgeryValidationFailedResult) {
            context.Result = new BadRequestObjectResult(
                new ApiResponse(Domain.Errors.AntiforgeryTokenVerificationFailed())
            );
        }
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}