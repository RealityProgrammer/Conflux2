using Conflux.Application.Dto;
using Conflux.Application.Services;

namespace Conflux.WebApi.Services.Implementations;

internal sealed class EmailJob(IEmailSender emailSender) : IEmailJob {
    public Task SendAsync(EmailMessage message) {
        return emailSender.SendHtmlEmailAsync(
            message.ToEmail,
            message.Subject,
            message.Body,
            CancellationToken.None);
    }
}