using System.Runtime.InteropServices;

namespace Flip.Tests;

public class AudioTests
{
    [Theory]
    [InlineData(0x80070005)]   // Zugriff verweigert
    [InlineData(0x80070002)]   // nicht gefunden
    [InlineData(0x80070057)]   // falscher Parameter
    [InlineData(0x80004002)]   // Schnittstelle fehlt
    public void Jeder_Fehlercode_wird_zur_COMException(uint code)
    {
        var error = Assert.Throws<COMException>(() => Audio.Check(unchecked((int)code)));
        Assert.Equal(unchecked((int)code), error.HResult);
        Assert.NotEmpty(error.Message);
    }

    [Fact]
    public void Erfolg_wirft_nichts() => Audio.Check(0);
}
