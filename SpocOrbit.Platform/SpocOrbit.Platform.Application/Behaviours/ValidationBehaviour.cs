using SpocOrbit.Platform.Domain.Exceptions;
using FluentValidation;
using MediatR;

namespace SpocOrbit.Platform.Application.Behaviours;

/// <summary>
/// Runs all FluentValidation validators registered for a request before it reaches its handler.
/// A failure throws <see cref="ValidationException"/>, which the API maps to HTTP 422.
/// </summary>
public sealed class ValidationBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehaviour(IEnumerable<IValidator<TRequest>> validators) => _validators = validators;

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!_validators.Any())
        {
            return await next().ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)))
                                .ConfigureAwait(false);

        var failures = results.SelectMany(r => r.Errors).Where(f => f is not null).ToList();
        if (failures.Count != 0)
        {
            var errors = failures
                .GroupBy(f => f.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

            throw new SpocOrbit.Platform.Domain.Exceptions.ValidationException(errors);
        }

        return await next().ConfigureAwait(false);
    }
}
