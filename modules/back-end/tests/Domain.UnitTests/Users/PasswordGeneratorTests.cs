using Domain.Users;

namespace Domain.UnitTests.Users;

public class PasswordGeneratorTests
{
    [Fact]
    public void New_ReturnsSixteenCharacterString()
    {
        var password = PasswordGenerator.New();

        Assert.Equal(16, password.Length);
    }

    [Fact]
    public void New_TwoSuccessiveCalls_ReturnDifferentValues()
    {
        var a = PasswordGenerator.New();
        var b = PasswordGenerator.New();

        Assert.NotEqual(a, b);
    }
}
