namespace SpocOrbit.Platform.Application.Models.BaseResponse;

/// <summary>
/// Uniform response envelope returned by the API. Every endpoint wraps its payload
/// so clients get a consistent shape for success and failure.
/// </summary>
public class ApiResponse<T>
{
    public bool Success { get; init; }
    public T? Payload { get; init; }
    public string? Message { get; init; }
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }

    public static ApiResponse<T> Ok(T payload, string? message = null) =>
        new() { Success = true, Payload = payload, Message = message };

    public static ApiResponse<T> Fail(string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors };
}
