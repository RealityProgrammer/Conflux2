using Conflux.Domain.Enums;

namespace Conflux.Application.Features.Server;

public interface IServerCommand : IMessage {
    Guid ServerId { get; }
    IEnumerable<ServerPermission> RequiredPermissions { get; }
}