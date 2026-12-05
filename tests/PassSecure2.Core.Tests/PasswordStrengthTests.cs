using PassSecure2.Core.Security;
using Xunit;

namespace PassSecure2.Core.Tests;

/// <summary>Medidor de força: avisa, não bloqueia.</summary>
public class PasswordStrengthTests
{
    [Theory]
    [InlineData("joaosilvasantos150390")]   // DDMMAA
    [InlineData("joaosilvasantos19900315")] // AAAAMMDD
    [InlineData("joaosilva1985santos8231")] // ano em bloco de 4
    public void Date_in_digits_warns(string pw) =>
        Assert.Contains(PasswordStrength.Evaluate(pw).Warnings, w => w.Contains("date"));

    [Fact]
    public void Repeated_digit_block_warns() =>
        Assert.Contains(PasswordStrength.Evaluate("casazulverde121212").Warnings, w => w.Contains("pattern"));

    [Fact]
    public void Random_digits_do_not_warn_about_dates() =>
        Assert.DoesNotContain(PasswordStrength.Evaluate(PasswordPolicy.Example).Warnings, w => w.Contains("date"));

    [Fact]
    public void Long_mixed_password_is_very_strong()
    {
        var r = PasswordStrength.Evaluate("Kx7#mPq2 vRt9!Lw4 zN8&bQ3s");
        Assert.Equal(PasswordStrength.Level.MuitoForte, r.Level);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Example_passes_policy() => Assert.Null(PasswordPolicy.Validate(PasswordPolicy.Example, PasswordPolicy.Example));
}

/// <summary>Endereços de doação: formato certo (evita erro de digitação que mandaria dinheiro para o lugar errado).</summary>
public class SupportInfoTests
{
    [Fact]
    public void Donation_addresses_have_valid_shape()
    {
        var btc = PassSecure2.Core.About.SupportInfo.Coins.Single(c => c.Name.Contains("BTC")).Address;
        var eth = PassSecure2.Core.About.SupportInfo.Coins.Single(c => c.Name.Contains("ETH")).Address;
        Assert.Matches("^bc1q[02-9ac-hj-np-z]{38}$", btc);
        Assert.Matches("^0x[0-9a-f]{40}$", eth);
    }
}
