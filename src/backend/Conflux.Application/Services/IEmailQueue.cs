using Conflux.Application.Dto;

namespace Conflux.Application.Services;

public interface IEmailQueue {
    void Enqueue(EmailMessage message);
}