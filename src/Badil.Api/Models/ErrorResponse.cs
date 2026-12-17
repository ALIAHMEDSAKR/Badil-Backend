namespace Badil.Api.Models;

/// <summary>
/// Stable API error contract shared by validation and unexpected server errors.
/// The HTTP status code is returned by the response status line, not duplicated here.
/// </summary>
public sealed record ErrorResponse(
    string Code,
    string Message,
    Dictionary<string, string[]> ValidationErrors);
