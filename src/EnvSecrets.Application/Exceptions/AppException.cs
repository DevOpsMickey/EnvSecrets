namespace EnvSecrets.Application.Exceptions;

/// <summary>
/// Use-case failure identified by a stable code.
/// </summary>
public sealed class AppException : Exception
{
    /// <summary>Stable error code.</summary>
    public string Code { get; }

    /// <summary>Creates an exception whose message is the stable code.</summary>
    public AppException(string code)
        : base(code)
    {
        Code = code;
    }
}
