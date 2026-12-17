using Conflux.Application.Dto;
using Hangfire;

namespace Conflux.WebApi.Services;

internal interface IEmailJob {
    [Queue("emails")]
    [AutomaticRetry(Attempts = 5, DelaysInSeconds = [10, 30, 120, 600, 1800])]
    Task SendAsync(EmailMessage message);
}