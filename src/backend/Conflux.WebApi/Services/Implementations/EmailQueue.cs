using Conflux.Application.Dto;
using Conflux.Application.Services;
using Hangfire;

namespace Conflux.WebApi.Services.Implementations;

internal sealed class EmailQueue(
    IBackgroundJobClient backgroundJobClient
) : IEmailQueue {
    public void Enqueue(EmailMessage message) {
        backgroundJobClient.Enqueue<IEmailJob>(job => job.SendAsync(message));
    }
}