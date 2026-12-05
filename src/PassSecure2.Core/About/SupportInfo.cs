namespace PassSecure2.Core.About;

/// <summary>Dados do botão "Apoiar o projeto" (mesmos endereços dos outros apps do ElChefZ). Doação é opcional.</summary>
public static class SupportInfo
{
    public const string RepoUrl = "https://github.com/ElChefZ/PassSecure";
    public const string SupportUrl = RepoUrl + "#support-the-project";

    public static readonly IReadOnlyList<SupportCoin> Coins =
    [
        new("Bitcoin (BTC)", "Bitcoin (Native SegWit)", "bc1qnkpm79xsymwn0w6gyq7hthrhd247r9pcysqs2w"),
        new("Ethereum (ETH)", "Ethereum / ERC-20", "0xaaee7cd8a131bca4372ef14823a9dfe12f2108e3"),
    ];
}

/// <summary>Uma moeda aceita para doação.</summary>
public sealed record SupportCoin(string Name, string Network, string Address);
