using EnvSecrets.Domain.Common;
using EnvSecrets.Domain.Entities;
using EnvSecrets.Domain.Enums;
using EnvSecrets.Domain.Exceptions;
using EnvSecrets.Domain.Rules;

namespace EnvSecrets.Domain.Tests;

public class SecretTests
{
    [Fact]
    public void Create_StoresProtectedPayloadAndStartsAtVersionOne()
    {
        var secret = Sample();
        Assert.Equal(1, secret.CurrentVersionNumber);
        Assert.Equal("/Logging/LogLevel/Default", secret.Path);
        Assert.Equal(JsonValueType.String, secret.ValueType);
        Assert.Equal(12, secret.Nonce.Length);
        Assert.Equal(16, secret.AuthenticationTag.Length);
    }

    [Fact]
    public void ReplaceProtectedValue_IncrementsVersionAndDoesNotKeepOldNonce()
    {
        var secret = Sample();
        var previousNonce = secret.Nonce.ToArray();
        var version = secret.ReplaceProtectedValue(Payload(9));
        Assert.Equal(2, version);
        Assert.Equal(2, secret.CurrentVersionNumber);
        Assert.NotEqual(previousNonce, secret.Nonce);
    }

    [Fact]
    public void Create_RejectsMissingValueType()
    {
        var error = Assert.Throws<DomainException>(() => Secret.Create(
            Guid.NewGuid(),
            "Default",
            "/Default",
            null,
            SecretType.Generic,
            JsonValueType.None,
            false,
            Payload(1)));
        Assert.Equal("Secret.ValueType.Invalid", error.Code);
    }

    [Fact]
    public void Payload_RejectsReusedShortNonce()
    {
        var error = Assert.Throws<DomainException>(() => new ProtectedPayload(1, [1], new byte[8], new byte[16]));
        Assert.Equal("Secret.Cipher.NonceInvalid", error.Code);
    }

    [Fact]
    public void Version_RestoreIsANewRow()
    {
        var secret = Sample();
        var created = SecretVersion.Create(
            secret.Id,
            1,
            SecretVersionChangeType.Created,
            Payload(1),
            "Created",
            null,
            DateTime.UnixEpoch);
        var restored = SecretVersion.Create(
            secret.Id,
            2,
            SecretVersionChangeType.Restored,
            Payload(2),
            "Restored version 1",
            null,
            DateTime.UnixEpoch.AddMinutes(1));

        Assert.NotEqual(created.Id, restored.Id);
        Assert.Equal(SecretVersionChangeType.Restored, restored.ChangeType);
        Assert.NotEqual(created.Nonce, restored.Nonce);
    }

    [Fact]
    public void Pointer_EscapesSlashInSegment()
    {
        var path = JsonPointer.Combine("/ReportOptions", "a/b");
        Assert.Equal("/ReportOptions/a~1b", path);
        Assert.Equal("a/b", JsonPointer.Leaf(path));
        Assert.Equal("/ReportOptions", JsonPointer.Parent(path));
    }

    private static Secret Sample() => Secret.Create(
        Guid.NewGuid(),
        "Default",
        "/Logging/LogLevel/Default",
        "level",
        SecretType.Generic,
        JsonValueType.String,
        false,
        Payload(1));

    private static ProtectedPayload Payload(byte marker) =>
        new(1, [marker], Enumerable.Repeat(marker, 12).ToArray(), Enumerable.Repeat(marker, 16).ToArray());
}
