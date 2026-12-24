namespace FastBip.Errors;

/// <summary>
/// A failure the client can act on, carrying the HTTP status it should produce.
/// Services throw these instead of generic BCL exceptions so a controller never
/// has to translate exception types into status codes (and cannot forget to).
/// </summary>
public class ApiException : Exception
{
    public ApiException(int statusCode, string message) : base(message) => StatusCode = statusCode;

    public int StatusCode { get; }
}

/// <summary>400 — the request is well formed but the values are not acceptable.</summary>
public sealed class BadRequestException(string message) : ApiException(400, message);

/// <summary>401 — the credentials are wrong or the account cannot sign in.</summary>
public sealed class InvalidCredentialsException(string message) : ApiException(401, message);

/// <summary>404 — the resource does not exist or is outside the caller's workspace.</summary>
public sealed class NotFoundException(string message) : ApiException(404, message);

/// <summary>409 — the request loses a race or a state-machine rule (e.g. order status).</summary>
public sealed class ConflictException(string message) : ApiException(409, message);

/// <summary>503 — a service the action needs (e.g. email sending) is not set up.</summary>
public sealed class ServiceUnavailableException(string message) : ApiException(503, message);
