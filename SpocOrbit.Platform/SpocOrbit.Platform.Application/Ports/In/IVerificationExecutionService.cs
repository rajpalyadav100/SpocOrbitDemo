using SpocOrbit.Platform.Application.Models.Verification;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-FIX-002: runs one claimed verification run to its end (re-check, compare, hand the result to
/// <see cref="IProblemResolutionService"/>). Never throws to the worker except for host cancellation.</summary>
public interface IVerificationExecutionService
{
    Task ExecuteAsync(VerificationRunRow run, CancellationToken ct = default);
}
