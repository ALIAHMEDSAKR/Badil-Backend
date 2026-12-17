using FluentValidation.Results;

namespace Badil.Application.Common.Exceptions;

public sealed class RequestValidationException : Exception
{
    public Dictionary<string, string[]> Errors { get; }

    public RequestValidationException(IEnumerable<ValidationFailure> failures)
        : base("One or more validation errors occurred.")
    {
        ArgumentNullException.ThrowIfNull(failures);

        var failureList = failures.ToArray();
        if (failureList.Length == 0)
        {
            throw new ArgumentException(
                "At least one validation failure is required.",
                nameof(failures));
        }

        Errors = failureList
            .GroupBy(
                failure => string.IsNullOrWhiteSpace(failure.PropertyName)
                    ? "Request"
                    : failure.PropertyName,
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(failure => failure.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }
}
