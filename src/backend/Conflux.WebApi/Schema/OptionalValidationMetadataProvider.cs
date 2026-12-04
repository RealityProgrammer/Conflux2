using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Conflux.WebApi.Schema;

internal sealed class OptionalValidationMetadataProvider : IValidationMetadataProvider {
    public void CreateValidationMetadata(ValidationMetadataProviderContext context) {
        var type = context.Key.ModelType;
        var underlyingType = Nullable.GetUnderlyingType(type) ?? type;

        if (underlyingType.IsGenericType && underlyingType.GetGenericTypeDefinition() == typeof(Conflux.Domain.Optional<>)) {
            context.ValidationMetadata.ValidateChildren = false;
            context.ValidationMetadata.IsRequired = false;
        }
    }
}