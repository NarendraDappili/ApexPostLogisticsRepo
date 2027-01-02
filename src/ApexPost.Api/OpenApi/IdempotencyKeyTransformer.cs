using ApexPost.Api.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace ApexPost.Api.OpenApi;

/// <summary>Documents the two optional headers of every POST and PATCH that <see cref="IdempotencyMiddleware"/> handles.</summary>
internal sealed class IdempotencyKeyTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var description = context.Description;
        if (description.HttpMethod is not ("POST" or "PATCH") || description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return Task.CompletedTask;

        operation.Parameters ??= [];
        operation.Parameters.Add(Header(IdempotencyMiddleware.KeyHeader,
            "A GUID for this change. Sending the same request again with the same key changes nothing: the first response comes back, "
            + $"with `{IdempotencyMiddleware.ReplayedHeader}: true`. Only a success is remembered, so a failed request can be sent again with its key. "
            + "A key that was used for a different request is a 400."));
        operation.Parameters.Add(Header(IdempotencyMiddleware.DeviceHeader, "The GUID of the device that sends the change. It is stored with the key."));
        return Task.CompletedTask;
    }

    private static OpenApiParameter Header(string name, string description) => new()
    {
        Name = name,
        In = ParameterLocation.Header,
        Description = description,
        Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
    };
}
