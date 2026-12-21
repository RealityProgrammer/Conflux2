namespace Conflux.Application.Dto;

public sealed record EmailMessage(string ToEmail, string Subject, string Body);