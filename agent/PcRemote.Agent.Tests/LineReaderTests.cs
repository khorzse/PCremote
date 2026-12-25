using System.Text;
using PcRemote.Agent.Net;

namespace PcRemote.Agent.Tests;

public class LineReaderTests
{
    private static LineReader Reader(string text, int maxBytes = 8192) =>
        new(new MemoryStream(Encoding.UTF8.GetBytes(text)), maxBytes);

    [Fact]
    public async Task ReadsLinesInOrder_ThenNullAtEnd()
    {
        var reader = Reader("első\nmásodik\r\n");
        Assert.Equal("első", await reader.ReadLineAsync(default));
        Assert.Equal("második", await reader.ReadLineAsync(default));
        Assert.Null(await reader.ReadLineAsync(default));
    }

    [Fact]
    public async Task KeepsUtf8Accents()
    {
        Assert.Equal("Árvíztűrő tükörfúrógép", await Reader("Árvíztűrő tükörfúrógép\n").ReadLineAsync(default));
    }

    [Fact]
    public async Task LineAtLimit_IsAccepted()
    {
        var line = new string('a', 8192);
        Assert.Equal(line, await Reader(line + "\n").ReadLineAsync(default));
    }

    [Fact]
    public async Task LineOverLimit_Throws()
    {
        var reader = Reader(new string('a', 8193) + "\n");
        await Assert.ThrowsAsync<LineTooLongException>(() => reader.ReadLineAsync(default));
    }

    [Fact]
    public async Task UnterminatedLineAtEnd_ReturnsNull()
    {
        Assert.Null(await Reader("félbehagyott").ReadLineAsync(default));
    }
}
