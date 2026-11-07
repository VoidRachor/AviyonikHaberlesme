using Aviyonik.Protokol.Dogrulama;

namespace Aviyonik.Protokol.Tests;

public class Crc8HesaplayiciTests
{
    [Fact]
    public void Hesaplayici_F4Donmeli()
    {
        var veri = "123456789"u8;
        var sonuc = CRC8Hesaplayici.Hesapla(veri);

        Assert.Equal(0xF4, sonuc);
    }
}