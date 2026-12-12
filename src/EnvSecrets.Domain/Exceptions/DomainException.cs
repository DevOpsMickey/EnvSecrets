namespace EnvSecrets.Domain.Exceptions;

/// <summary>
/// Business rule violation identified by a stable code.
/// The code is the message so logs stay language-neutral and free of secret values.
/// </summary>
public class DomainException : Exception
{
    /// <summary>
    /// Stable error code, for example <c>Project.Name.Required</c>.
    /// </summary>
    public string Code { get; }

    /// <summary>
    /// Creates an exception for the given stable code.
    /// </summary>
    public DomainException(string code)
        : base(code)
    {
        Code = code;
    }
}
