using Aviyonik.Protokol.Dogrulama;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;

namespace Aviyonik.Protokol.Tests;

public class PaketSerilestiricisiTests
{
    [Fact]
    public void Serilestir_GecerliPayload_DogruFrameOlusturmali()
    {
        byte[] payload = [0x17, 0x26];

        var sonuc = PaketSerilestiricisi.Serilestir(PaketKimligi.HaberlesmePaket1, payload);

        Assert.Equal(7, sonuc.Length);
        Assert.Equal(0xA9, sonuc[0]);
        Assert.Equal(0xE9, sonuc[1]);
        Assert.Equal(3, sonuc[2]);
        Assert.Equal(2, sonuc[3]);
        Assert.Equal(payload, sonuc.AsSpan(4, 2).ToArray());

        var crc = CRC8Hesaplayici.Hesapla(sonuc.AsSpan(0, 6));

        Assert.Equal(crc, sonuc[6]);
    }

    [Fact]
    public void Serilestir_256BytePayload_HataFirlatmali()
    {
        var payload = new byte[256];

        Assert.Throws<ArgumentOutOfRangeException>(() => PaketSerilestiricisi.Serilestir(PaketKimligi.HaberlesmePaket1, payload));
    }

    [Fact]
    public void Serilestir_BosPayload_BesByteFrameOlusturmali()
    {
        byte[] payload = [];

        var sonuc = PaketSerilestiricisi.Serilestir(PaketKimligi.HaberlesmePaket1, payload);

        Assert.Equal(5, sonuc.Length);
        Assert.Equal(0, sonuc[3]);
    }
    
}