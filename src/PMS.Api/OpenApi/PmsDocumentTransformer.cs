using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace PMS.Api.OpenApi;

/// <summary>
/// Fills in the parts of the OpenAPI document that the generator cannot infer: who the API is, where it
/// is served, how to authenticate, and what each tag means. Scalar renders this document directly, so
/// everything here is what a reader sees at <c>/scalar/v1</c>.
/// </summary>
public sealed class PmsDocumentTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Name of the security scheme the operation transformer references.</summary>
    public const string BearerSchemeName = "Bearer";

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);

        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";

        document.Info = new OpenApiInfo
        {
            Title = "PMS-2027 API",
            Version = version,
            Description =
                "Faculty performance management for SMU / SMIMS, built on a dynamic form and workflow "
                + "platform.\n\n"
                + "**Authentication is passwordless.** `POST /api/auth/email/start` emails a single-use "
                + "link; `POST /api/auth/email/verify` exchanges its token for an access token and a "
                + "refresh token. Send the access token as `Authorization: Bearer <token>`.\n\n"
                + "**Authorisation is deny-by-default.** Every endpoint requires an authenticated user "
                + "unless it is marked anonymous, and an unmatched route answers 401 rather than 404.\n\n"
                + "**Errors** use the problem-details contract with `code` and `traceId` extensions, so a "
                + "client can branch on `code` instead of parsing prose.",
            Contact = new OpenApiContact { Name = "PMS-2027" }
        };

        document.Servers =
        [
            new OpenApiServer { Url = "/", Description = "This host" }
        ];

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>(StringComparer.Ordinal);
        document.Components.SecuritySchemes[BearerSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description =
                "Access token from `POST /api/auth/email/verify` or `POST /api/auth/refresh`. "
                + "Lifetime is 15 minutes by default; rotate it with the refresh token."
        };

        document.Tags = new HashSet<OpenApiTag>
        {
            new()
            {
                Name = "Auth",
                Description = "Passwordless sign-in, token rotation and session lifecycle. Anonymous "
                    + "except `logout-all`, `me` and `sessions`."
            },
            new()
            {
                Name = "Forms",
                Description = "Versioned form templates and their submissions. Reading and submitting "
                    + "need a signed-in user; creating, editing, publishing and archiving need the "
                    + "Administrator role. Answers are validated against the published schema on the "
                    + "server."
            },
            new()
            {
                Name = "System",
                Description = "Anonymous build and environment diagnostics, plus the appraisal state "
                    + "machine the frontend renders from."
            },
            new()
            {
                Name = "Administration",
                Description = "Seeding control and user CRUD for the running process. Every action "
                    + "requires the Administrator role."
            }
        };

        return Task.CompletedTask;
    }
}

/// <summary>
/// Marks each operation that needs a token with the bearer requirement, so Scalar shows an Authorize
/// button and sends the header on "Try it". Anonymous operations are left without a requirement.
/// </summary>
public sealed class PmsOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        var metadata = context.Description.ActionDescriptor.EndpointMetadata;

        var isAnonymous = metadata.OfType<IAllowAnonymous>().Any();
        var requiresAuthentication = metadata.OfType<IAuthorizeData>().Any();

        if (isAnonymous || !requiresAuthentication)
        {
            return Task.CompletedTask;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(PmsDocumentTransformer.BearerSchemeName, context.Document)] = []
        });

        return Task.CompletedTask;
    }
}
