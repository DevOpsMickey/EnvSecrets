namespace EnvSecrets.Domain.Rules;

/// <summary>
/// Shared length limits for domain fields.
/// </summary>
public static class FieldLimits
{
    /// <summary>Maximum project name length.</summary>
    public const int ProjectName = 100;

    /// <summary>Maximum environment name length.</summary>
    public const int EnvironmentName = 100;

    /// <summary>Maximum secret or JSON property name length.</summary>
    public const int SecretName = 256;

    /// <summary>Maximum description length.</summary>
    public const int Description = 2000;

    /// <summary>Maximum icon key length.</summary>
    public const int IconKey = 64;

    /// <summary>Maximum color key length.</summary>
    public const int ColorKey = 32;

    /// <summary>Maximum JSON pointer length.</summary>
    public const int Path = 1024;

    /// <summary>Maximum audit or change description length.</summary>
    public const int AuditDescription = 500;

    /// <summary>Minimum automatic lock timeout in minutes. Zero disables the timer.</summary>
    public const int AutoLockMinutesMin = 0;

    /// <summary>Maximum automatic lock timeout in minutes.</summary>
    public const int AutoLockMinutesMax = 1440;

    /// <summary>Minimum clipboard clear delay in seconds.</summary>
    public const int ClipboardDelayMin = 5;

    /// <summary>Maximum clipboard clear delay in seconds.</summary>
    public const int ClipboardDelayMax = 300;

    /// <summary>Argon2id memory lower bound in kibibytes (8 MiB).</summary>
    public const int KdfMemoryKiBMin = 8 * 1024;

    /// <summary>Argon2id memory upper bound in kibibytes (256 MiB).</summary>
    public const int KdfMemoryKiBMax = 256 * 1024;

    /// <summary>Argon2id iteration lower bound.</summary>
    public const int KdfIterationsMin = 1;

    /// <summary>Argon2id iteration upper bound.</summary>
    public const int KdfIterationsMax = 10;

    /// <summary>Argon2id parallelism lower bound.</summary>
    public const int KdfParallelismMin = 1;

    /// <summary>Argon2id parallelism upper bound.</summary>
    public const int KdfParallelismMax = 4;

    /// <summary>Required salt length in bytes.</summary>
    public const int SaltLength = 16;

    /// <summary>Required AES-GCM nonce length in bytes.</summary>
    public const int NonceLength = 12;

    /// <summary>Required AES-GCM tag length in bytes.</summary>
    public const int TagLength = 16;

    /// <summary>Supported protected-payload format version.</summary>
    public const int PayloadFormatVersion = 1;
}
