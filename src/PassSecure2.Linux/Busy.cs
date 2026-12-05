namespace PassSecure2.Linux;

/// <summary>Uma operação por vez nas pastas (tela principal, janela de senha e proteção automática
/// usam a mesma trava), para uma nunca atropelar a outra.</summary>
internal static class Busy
{
    public static readonly SemaphoreSlim Gate = new(1, 1);
}
