namespace Conflux.Application.Features.Server;

public interface IServerMemberInteractCommand : IServerCommand {
    Guid InteractMemberUserId { get; }
}