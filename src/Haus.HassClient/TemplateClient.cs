using System.Diagnostics.CodeAnalysis;

namespace Haus.HassClient;

public interface ITemplateClient
{
    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "Home Assistant calls it a template. Nothing outside this repository references it."
    )]
    Task<string> RenderAsync(
        string template,
        object? variables = null,
        CancellationToken cancellationToken = default
    );
}

internal sealed class TemplateClient(IHassApiClient api) : ITemplateClient
{
    public Task<string> RenderAsync(
        string template,
        object? variables = null,
        CancellationToken cancellationToken = default
    ) => api.RenderTemplateAsync(template, variables, cancellationToken);
}
