using Conflux.Application.Enums;
using Conflux.Domain.Enums;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;

namespace Conflux.WebApi.Schema;

internal sealed class OpenApiDocumentTransformer : IOpenApiDocumentTransformer {
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken) {
        document.Components ??= new();

        var extraEnums = new[] {
            typeof(ServerPermission),
            typeof(InvitationExpireAfter),
            typeof(ChannelType),
            typeof(PermissionState),
        };

        foreach (var enumType in extraEnums) {
            if (document.Components.Schemas is { } schemas && !schemas.ContainsKey(enumType.Name)) {
                var enumSchema = new OpenApiSchema {
                    Type = JsonSchemaType.String,
                    Enum = [..Enum.GetNames(enumType).Select(n => JsonValue.Create(n))]
                };

                schemas.Add(enumType.Name, enumSchema);
            }
        }
        
        return Task.CompletedTask;
    }
}