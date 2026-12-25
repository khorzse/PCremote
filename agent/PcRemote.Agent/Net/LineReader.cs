using System.Text;

namespace PcRemote.Agent.Net;

// Saját sorolvasót használunk, mert a beépített ReadLine nem korlátozza a sor hosszát. A 8 KB-nál nagyobb vagy sortörés
// nélkül növekvő üzenet hibával leáll.
public sealed class LineReader(Stream stream, int maxBytes)
{
    private readonly byte[] _buffer = new byte[4096];
    private readonly MemoryStream _line = new();
    private int _start, _end;

    public async Task<string?> ReadLineAsync(CancellationToken ct)
    {
        _line.SetLength(0);
        while (true)
        {
            if (_start == _end)
            {
                _start = 0;
                _end = await stream.ReadAsync(_buffer, ct);
                if (_end == 0) return null;
            }

            int newline = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            int count = (newline < 0 ? _end : newline) - _start;
            if (_line.Length + count > maxBytes) throw new LineTooLongException();
            _line.Write(_buffer, _start, count);

            if (newline < 0)
            {
                _start = _end;
                continue;
            }

            _start = newline + 1;
            var bytes = _line.GetBuffer().AsSpan(0, (int)_line.Length);
            if (bytes.Length > 0 && bytes[^1] == (byte)'\r') bytes = bytes[..^1];
            return Encoding.UTF8.GetString(bytes);
        }
    }
}

public sealed class LineTooLongException() : Exception("A sor túl hosszú.");
