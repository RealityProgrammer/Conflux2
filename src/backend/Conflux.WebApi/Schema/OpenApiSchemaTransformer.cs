using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Conflux.WebApi.Schema;

internal sealed class OpenApiSchemaTransformer : IOpenApiSchemaTransformer {
    public Task TransformAsync(
        OpenApiSchema schema, 
        OpenApiSchemaTransformerContext context, 
        CancellationToken cancellationToken
    ) {
        // ASP.NET Core accept string for number field, so make openapi strip that
        if (schema.Type.HasValue && schema.Type.Value.HasFlag(JsonSchemaType.Integer)) {
            schema.Type &= ~JsonSchemaType.String;
        }
        
        var targetType = context.JsonTypeInfo.Type ?? context.ParameterDescription?.Type;
        
        if (targetType == null) {
            return Task.CompletedTask;
        }
        
        var underlyingEnumType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        
        if (underlyingEnumType.IsEnum) {
            ConfigureEnumSchema(schema, underlyingEnumType);
            return Task.CompletedTask;
        }
        
        // intercept collection types
        if (targetType.IsGenericType) {
            var typeDef = targetType.GetGenericTypeDefinition();
            
            // if type is dictionary, grab the key type, check if it is an enum and generate the schema of it.
            if (typeDef == typeof(Dictionary<,>) || typeDef == typeof(IDictionary<,>) || typeDef == typeof(IReadOnlyDictionary<,>)) {
                var genericArgs = targetType.GetGenericArguments();
                
                var keyType = genericArgs[0];
                var valueType = genericArgs[1];
            
                var valueSchema = schema.AdditionalProperties ?? new OpenApiSchema();
                
                if (valueType.IsEnum && valueSchema is OpenApiSchema concreteValueSchema) {
                    ConfigureEnumSchema(concreteValueSchema, valueType);
                }
                
                if (keyType.IsEnum) {
                    schema.Type = JsonSchemaType.Object;
                    schema.Properties ??= new Dictionary<string, IOpenApiSchema>();

                    foreach (var name in Enum.GetNames(keyType)) {
                        schema.Properties[name] = valueSchema;
                    }

                    schema.AdditionalProperties = null;
                }
                
                return Task.CompletedTask;
            }

            // same to List element type
            if (typeDef == typeof(List<>) || typeDef == typeof(IList<>) || typeDef == typeof(IReadOnlyList<>)) {
                var elementType = targetType.GetGenericArguments()[0];

                if (elementType.IsEnum && schema.Items is OpenApiSchema itemSchema) {
                    ConfigureEnumSchema(itemSchema, elementType);
                }

                return Task.CompletedTask;
            }
            
            if (typeDef == typeof(Conflux.Domain.Optional<>)) {
                var elementType = targetType.GetGenericArguments()[0];
                
                schema.Properties?.Clear();
                schema.AdditionalProperties = null;
                schema.Type = null;
                schema.Items = null;
                
                schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                schema.Extensions["x-optional"] = new JsonNodeExtension(true);

                MapTypeToSchema(schema, elementType);
                
                return Task.CompletedTask;
            }
        }
        
        if (targetType == typeof(Conflux.Domain.Error)) {
            schema.Type = JsonSchemaType.Object;

            schema.Properties = new Dictionary<string, IOpenApiSchema> {
                ["code"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null },
                ["message"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null },
                ["details"] = new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Object | JsonSchemaType.Null },
            };
            
            return Task.CompletedTask;
        }

        if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object && schema.Properties is not null) {
            schema.Required ??= new HashSet<string>();

            foreach (var property in context.JsonTypeInfo.Properties) {
                // detect properties whose type is Optional<T>
                var propType = property.PropertyType;
                
                if (!propType.IsGenericType || propType.GetGenericTypeDefinition() != typeof(Conflux.Domain.Optional<>)) {
                    continue;
                }
                
                var innerType = propType.GetGenericArguments()[0];
                
                var inline = new OpenApiSchema();
                MapTypeToSchema(inline, innerType);

                // replace the $ref with the inline schema
                schema.Properties[property.Name] = inline;
                
                // make the property optional (undefined-able)
                schema.Required.Remove(property.Name);
            }
        }

        return Task.CompletedTask;
        
        static void ConfigureEnumSchema(OpenApiSchema schema, Type enumType) {
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            schema.Enum = [..Enum.GetNames(enumType).Select(n => JsonValue.Create(n))];
        }
        
        static void MapTypeToSchema(OpenApiSchema schema, Type type) {
            var isNullable = Nullable.GetUnderlyingType(type) != null;
            var underlyingType = isNullable ? Nullable.GetUnderlyingType(type)! : type;

            if (underlyingType.IsEnum) {
                ConfigureEnumSchema(schema, underlyingType);
                if (isNullable && schema.Type.HasValue) schema.Type |= JsonSchemaType.Null;
                return;
            }

            // Primitives
            if (underlyingType == typeof(string)) {
                schema.Type = JsonSchemaType.String;
            } else if (underlyingType == typeof(bool)) {
                schema.Type = JsonSchemaType.Boolean;
            } else if (underlyingType == typeof(int) || underlyingType == typeof(long) || underlyingType == typeof(short) || underlyingType == typeof(byte)) {
                schema.Type = JsonSchemaType.Integer;
            } else if (underlyingType == typeof(float) || underlyingType == typeof(double) || underlyingType == typeof(decimal)) {
                schema.Type = JsonSchemaType.Number;
            } else if (underlyingType == typeof(Guid)) {
                schema.Type = JsonSchemaType.String;
                schema.Format = "uuid";
            } else if (underlyingType == typeof(DateTime) || underlyingType == typeof(DateTimeOffset)) {
                schema.Type = JsonSchemaType.String;
                schema.Format = "date-time";
            } 
            // Arrays & Lists
            else if (underlyingType.IsArray) {
                schema.Type = JsonSchemaType.Array;
                schema.Items = new OpenApiSchema();
                
                MapTypeToSchema((OpenApiSchema)schema.Items, underlyingType.GetElementType()!);
            } else if (underlyingType.IsGenericType && (
                underlyingType.GetGenericTypeDefinition() == typeof(List<>) || 
                underlyingType.GetGenericTypeDefinition() == typeof(IList<>) || 
                underlyingType.GetGenericTypeDefinition() == typeof(IEnumerable<>) || 
                underlyingType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
            ) {
                schema.Type = JsonSchemaType.Array;
                schema.Items = new OpenApiSchema();
                
                MapTypeToSchema((OpenApiSchema)schema.Items, underlyingType.GetGenericArguments()[0]);
            } else {
                schema.Metadata ??= new Dictionary<string, object>();
                schema.Metadata["x-schema-id"] = underlyingType.Name;
            }
            
            if (isNullable && schema.Type.HasValue) {
                schema.Type |= JsonSchemaType.Null;
            }
        }
    }
}