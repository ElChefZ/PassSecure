using PassSecure2.Core.Localization;
using System.Buffers.Binary;
using System.Text;

namespace PassSecure2.Core.Protection;

/// <summary>
/// Quando a pasta esconde os nomes, cada arquivo vira "&lt;aleatório&gt;.pss" na raiz e o nome
/// verdadeiro vai DENTRO do conteúdo criptografado, antes dos dados:
/// "PSN1" | data de modificação (8) | atributos (4) | tamanho do caminho (4) | caminho relativo (UTF-8, com '/').
/// Como faz parte do conteúdo cifrado, o nome fica secreto e protegido contra alteração.
/// </summary>
internal static class NameEnvelope
{
    public const int FixedSize = 4 + 8 + 4 + 4;
    public const int MaxPathBytes = 32 * 1024;
    public static ReadOnlySpan<byte> Magic => "PSN1"u8;

    public static byte[] BuildHeader(string relativePath, DateTime lastWriteUtc, FileAttributes attributes)
    {
        var path = Encoding.UTF8.GetBytes(relativePath.Replace(Path.DirectorySeparatorChar, '/'));
        if (path.Length == 0 || path.Length > MaxPathBytes)
            throw new InvalidDataException(L.T("Caminho de arquivo vazio ou longo demais."));
        var header = new byte[FixedSize + path.Length];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteInt64BigEndian(header.AsSpan(4), lastWriteUtc.Ticks);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(12), (int)attributes);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(16), path.Length);
        path.CopyTo(header, FixedSize);
        return header;
    }
}

/// <summary>Leitura: entrega primeiro o cabeçalho e depois o conteúdo do arquivo.</summary>
internal sealed class PrefixedStream : Stream
{
    private readonly byte[] _prefix;
    private readonly Stream _inner;
    private int _pos;

    public PrefixedStream(byte[] prefix, Stream inner)
    {
        _prefix = prefix;
        _inner = inner;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (_pos < _prefix.Length)
        {
            int n = Math.Min(buffer.Length, _prefix.Length - _pos);
            _prefix.AsSpan(_pos, n).CopyTo(buffer);
            _pos += n;
            return n;
        }
        return _inner.Read(buffer);
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

/// <summary>Escrita: separa o cabeçalho (nome, data, atributos) e manda o resto para o arquivo de destino.</summary>
internal sealed class EnvelopeSink : Stream
{
    private readonly Stream _content;
    private readonly MemoryStream _head = new();
    private int _needed = NameEnvelope.FixedSize;

    public EnvelopeSink(Stream content) => _content = content;

    public bool HeaderComplete { get; private set; }
    public string RelativePath { get; private set; } = "";
    public DateTime LastWriteUtc { get; private set; }
    public FileAttributes Attributes { get; private set; }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> data)
    {
        while (!HeaderComplete && data.Length > 0)
        {
            int take = Math.Min(data.Length, _needed - (int)_head.Length);
            _head.Write(data[..take]);
            data = data[take..];
            if (_head.Length < _needed) return;

            var h = _head.GetBuffer().AsSpan(0, (int)_head.Length);
            if (_needed == NameEnvelope.FixedSize)
            {
                if (!h[..4].SequenceEqual(NameEnvelope.Magic)) throw Invalid();
                int len = BinaryPrimitives.ReadInt32BigEndian(h[16..]);
                if (len <= 0 || len > NameEnvelope.MaxPathBytes) throw Invalid();
                _needed = NameEnvelope.FixedSize + len;
            }
            else
            {
                long ticks = BinaryPrimitives.ReadInt64BigEndian(h[4..]);
                if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks) throw Invalid();
                LastWriteUtc = new DateTime(ticks, DateTimeKind.Utc);
                Attributes = (FileAttributes)BinaryPrimitives.ReadInt32BigEndian(h[12..]);
                try { RelativePath = new UTF8Encoding(false, true).GetString(h[NameEnvelope.FixedSize..]); }
                catch (ArgumentException) { throw Invalid(); }
                HeaderComplete = true;
            }
        }
        if (data.Length > 0) _content.Write(data);
    }

    private static InvalidDataException Invalid() => new(L.T("Arquivo protegido sem o cabeçalho de nome (corrompido)."));

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => _content.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
