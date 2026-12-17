using System.ComponentModel.DataAnnotations;
using tvardero.ScreepsMcp.Screeps;

namespace tvardero.ScreepsMcp.Tests.Behavior;

public class ScreepsOptionsTests
{
    private static bool IsValid(ScreepsOptions o) =>
        Validator.TryValidateObject(o, new ValidationContext(o), null, true);

    [Fact]
    public void Token_IsEnough() => Assert.True(IsValid(new ScreepsOptions { Token = "t" }));

    [Fact]
    public void NoCredentials_IsInvalid() => Assert.False(IsValid(new ScreepsOptions()));

    [Fact]
    public void EmailWithoutPassword_IsInvalid() =>
        Assert.False(IsValid(new ScreepsOptions { Server = "http://localhost:21025", Email = "a@b.c" }));

    [Fact]
    public void EmailAndPassword_ValidOnPrivateServer() =>
        Assert.True(IsValid(new ScreepsOptions { Server = "http://localhost:21025", Email = "a@b.c", Password = "p" }));

    [Fact]
    public void EmailAndPassword_InvalidOnOfficialServer() =>
        Assert.False(IsValid(new ScreepsOptions { Email = "a@b.c", Password = "p" }));
}
