using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Utilities.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using WebAPI.Errors;

namespace WebAPI.OpenApi;

/// <summary>
/// Sets the document metadata and registers the JWT bearer security scheme,
/// applying it as a global requirement (mirrors the previous Swagger setup).
/// </summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info.Title = SwaggerMessages.Title;
        document.Info.Version = SwaggerMessages.Version;
        document.Info.TermsOfService = new Uri(SwaggerMessages.TermsOfService);
        document.Info.Contact = new OpenApiContact
        {
            Name = SwaggerMessages.ContactName,
            Url = new Uri(SwaggerMessages.ContactUrl)
        };
        document.Info.License = new OpenApiLicense
        {
            Name = "LICX",
            Url = new Uri(SwaggerMessages.LicenceUrl)
        };

        var bearerScheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "JWT access token only — without the 'Bearer ' prefix."
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = bearerScheme;

        document.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
            }
        ];

        return Task.CompletedTask;
    }
}

/// <summary>
/// Documents what every operation has in common: the error body, and no token for [AllowAnonymous].
/// </summary>
internal sealed class ResponseOperationTransformer : IOpenApiOperationTransformer
{
    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            operation.Security = []; // overrides the document-level requirement

        operation.Responses ??= new OpenApiResponses();
        if (operation.Responses.TryGetValue("204", out var noContent)) noContent.Content?.Clear();

        var schema = await context.GetOrCreateSchemaAsync(typeof(ApiProblem), null, cancellationToken);
        context.Document!.AddComponent(nameof(ApiProblem), schema);
        operation.Responses["default"] = new OpenApiResponse
        {
            Description = "Error",
            Content = new Dictionary<string, IOpenApiMediaType>
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchemaReference(nameof(ApiProblem), context.Document)
                }
            }
        };
    }
}
