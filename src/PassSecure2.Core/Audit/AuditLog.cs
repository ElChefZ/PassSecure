using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PassSecure2.Core.Identity;

namespace PassSecure2.Core.Audit;

public enum AuditEvent { Protect, Unprotect, UnlockFailed, Share, Revoke, ChangePassword, RotateKey, MetadataTampered, AddFiles, Unlock, Seal }

public sealed class AuditEntry
{
    public long Seq { get; set; }
    public DateTime TimeUtc { get; set; }
    public AuditEvent Event { get; set; }
    public string Folder { get; set; } = "";
    public string Details { get; set; } = "";
    public string PrevHash { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Signature { get; set; } = "";

    internal byte[] HashInput() =>
        Encoding.UTF8.GetBytes($"{Seq}\n{TimeUtc:O}\n{Event}\n{Folder}\n{Details}\n{PrevHash}");
}

public sealed record AuditVerification(bool IsValid, IReadOnlyList<AuditEntry> Entries, long? FirstInvalidSeq);

/// <summary>
/// Log de auditoria local (%LOCALAPPDATA%\PassSecure2\audit.log), uma entrada JSON por linha.
/// Cada entrada leva o hash da anterior (corrente) e é assinada com ML-DSA-65 pela identidade
/// do aparelho, então apagar, alterar ou reordenar entradas é detectado.
/// NUNCA grava senha, palavras, chaves ou o número calculado.
/// </summary>
public sealed class AuditLog
{
    private const string FileName = "audit.log";
    private readonly string _path;
    private readonly DeviceIdentity _identity;
    private readonly object _lock = new();
    private AuditEntry? _last;      // última entrada gravada (evita reler o arquivo inteiro a cada evento)
    private bool _lastLoaded;

    public AuditLog(string directory, DeviceIdentity identity)
    {
        System.IO.Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, FileName);
        _identity = identity;
    }

    public void Append(AuditEvent ev, string folder, string details = "")
    {
        lock (_lock)
        {
            if (!_lastLoaded) { _last = ReadAll().LastOrDefault(); _lastLoaded = true; }
            var last = _last;
            var entry = new AuditEntry
            {
                Seq = (last?.Seq ?? 0) + 1,
                TimeUtc = DateTime.UtcNow,
                Event = ev,
                Folder = folder,
                Details = details,
                PrevHash = last?.Hash ?? "",
            };
            var hash = SHA256.HashData(entry.HashInput());
            entry.Hash = Convert.ToHexString(hash);
            entry.Signature = Convert.ToBase64String(_identity.Sign(hash));
            File.AppendAllText(_path, JsonSerializer.Serialize(entry) + "\n");
            _last = entry;
        }
    }

    public AuditVerification Verify()
    {
        var entries = ReadAll();
        string prev = "";
        long expectedSeq = 1;
        foreach (var e in entries)
        {
            var hash = SHA256.HashData(e.HashInput());
            bool ok = e.Seq == expectedSeq && e.PrevHash == prev && Convert.ToHexString(hash) == e.Hash &&
                      Pq.MlDsa65.Verify(_identity.MlDsaPublic, hash, SafeBase64(e.Signature));
            if (!ok) return new(false, entries, e.Seq);
            prev = e.Hash;
            expectedSeq++;
        }
        return new(true, entries, null);
    }

    private List<AuditEntry> ReadAll()
    {
        if (!File.Exists(_path)) return [];
        var list = new List<AuditEntry>();
        foreach (var line in File.ReadLines(_path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try { list.Add(JsonSerializer.Deserialize<AuditEntry>(line) ?? new AuditEntry()); }
            catch (JsonException) { list.Add(new AuditEntry { Details = "(linha corrompida)" }); }
        }
        return list;
    }

    private static byte[] SafeBase64(string s)
    {
        try { return Convert.FromBase64String(s); } catch (FormatException) { return []; }
    }
}
