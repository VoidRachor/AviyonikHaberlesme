using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.Dogrulama;
using Aviyonik.Protokol.enums;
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
    
    // Haberlesme Paket 1 Testleri
    
    [Fact]
    public void Serilestir_Deserilestir_AyniPaketiDonmeli()
    {
        var paket = new Haberlesme1Paketi(17, 26, 5, -435, 2635, 1.27f, 42.68f);

        var veri = HaberlesmePaket1Serilestiricisi.Serilestir(paket);
        var sonuc = HaberlesmePaket1Serilestiricisi.Deserilestir(veri);

        Assert.Equal(15, veri.Length);
        Assert.Equal(paket, sonuc);
    }
    
    [Fact]
    public void Serilestir_ShortAlanlariLittleEndianYazmali()
    {
        var paket = new Haberlesme1Paketi(17, 26, 5, -435, 2635, 1.27f, 42.68f);

        var veri = HaberlesmePaket1Serilestiricisi.Serilestir(paket);

        Assert.Equal((byte)0x4D, veri[3]);
        Assert.Equal((byte)0xFE, veri[4]);

        Assert.Equal((byte)0x4B, veri[5]);
        Assert.Equal((byte)0x0A, veri[6]);
    }
    
    // Haberlesme Paket 2 Testleri
    
    [Fact]
    public void Serilestir_Deserilestir_AyniPaketiDonmeli_Paket2()
    {
        var paket = new Haberlesme2Paketi(254, 176, -278, -65425, 1, 6541.3154);

        var veri = HaberlesmePaket2Serilestiricisi.Serilestir(paket);
        var sonuc = HaberlesmePaket2Serilestiricisi.Deserilestir(veri);

        Assert.Equal(20, veri.Length);
        Assert.Equal(paket, sonuc);
    }
    
    [Fact]
    public void Serilestir_ShortAlanlariLittleEndianYazmali_Paket2()
    {
        var paket = new Haberlesme2Paketi(254, 176, -278, -65425, 1, 6541.3154);

        var veri = HaberlesmePaket2Serilestiricisi.Serilestir(paket);

        Assert.Equal([0xEA, 0xFE], veri[2..4]);
        Assert.Equal([0x6F, 0x00, 0xFF, 0xFF], veri[4..8]);
        Assert.Equal([0x01, 0x00, 0x00, 0x00], veri[8..12]);
        Assert.Equal([0x29, 0xED, 0x0D, 0xBE, 0x50, 0x8D, 0xB9, 0x40], veri[12..20]);
    }
    
    // Ayar Paket Testleri
    
    [Fact]
    public void AyarPaketi_RoundTrip_BasariliOlmali()
    {
        var paket = new AyarPaketi(AyarTipi.Ayar1, 1.5f);

        var veri = AyarPaketSerilestiricisi.Serilestir(paket);
        var sonuc = AyarPaketSerilestiricisi.Deserilestir(veri);

        Assert.Equal(5, veri.Length);
        Assert.Equal(paket, sonuc);
    }

    [Fact]
    public void AyarPaketi_LittleEndian_DogruOlmali()
    {
        var paket = new AyarPaketi(AyarTipi.Ayar1, 1.5f);

        var veri = AyarPaketSerilestiricisi.Serilestir(paket);

        Assert.Equal([0x14, 0x00, 0x00, 0xC0, 0x3F], veri);
    }

    [Fact]
    public void AyarPaketi_GecersizEnum_Reddedilmeli()
    {
        byte[] veri = [0xFF, 0x00, 0x00, 0xC0, 0x3F];

        Assert.Throws<ArgumentException>(() => AyarPaketSerilestiricisi.Deserilestir(veri));
    }

    [Fact]
    public void AyarPaketi_YanlisUzunluk_Reddedilmeli()
    {
        byte[] veri = [0x14, 0x00, 0x00];

        Assert.Throws<ArgumentException>(() => AyarPaketSerilestiricisi.Deserilestir(veri));
    }
    
    // Komut Paket Testleri
    
    [Theory]
    [InlineData(KomutTipi.Komut1, 0x07)]
    [InlineData(KomutTipi.Komut2, 0x08)]
    [InlineData(KomutTipi.Komut3, 0x09)]
    [InlineData(KomutTipi.AyarSorgu1, 0x0A)]
    [InlineData(KomutTipi.AyarSorgu2, 0x0B)]
    [InlineData(KomutTipi.AyarSorgu3, 0x0C)]
    [InlineData(KomutTipi.AyarSorgu4, 0x0D)]
    public void KomutPaketi_GecerliKomutlar_DogruSerilestirilmeli(KomutTipi komutTipi, byte beklenenDeger)
    {
        var paket = new KomutPaketi(komutTipi);

        var veri = KomutPaketSerilestiricisi.Serilestir(paket);
        var sonuc = KomutPaketSerilestiricisi.Deserilestir(veri);

        Assert.Equal([beklenenDeger], veri);
        Assert.Equal(paket, sonuc);
    }
    
    [Fact]
    public void KomutPaketi_Serilestir_GecersizEnum_ExceptionFirlatmali()
    {
        var paket = new KomutPaketi((KomutTipi)0xFF);

        Assert.Throws<ArgumentException>(() => KomutPaketSerilestiricisi.Serilestir(paket));
    }

    [Fact]
    public void KomutPaketi_Deserilestir_GecersizEnum_ExceptionFirlatmali()
    {
        byte[] veri = [0xFF];

        Assert.Throws<ArgumentException>(() => KomutPaketSerilestiricisi.Deserilestir(veri));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0x07, 0x08 })]
    public void KomutPaketi_Deserilestir_GecersizUzunluk_ExceptionFirlatmali(byte[] veri)
    {
        Assert.Throws<ArgumentException>(() => KomutPaketSerilestiricisi.Deserilestir(veri));
    }
    
    // Geri Bildirim Paket Testleri
    
    [Theory]
    [InlineData(CevapTipi.Ayar1, 0x14)]
    [InlineData(CevapTipi.AyarSorgu1, 0x0A)]
    public void GeriBeslemePaketi_RoundTrip_BasariliOlmali(CevapTipi cevapTipi, byte beklenenTip)
    {
        var paket = new GeriBeslemePaketi(cevapTipi, 25.5f);

        var veri = GeriBeslemePaketSerilestiricisi.Serilestir(paket);
        var sonuc = GeriBeslemePaketSerilestiricisi.Deserilestir(veri);

        Assert.Equal([beklenenTip, 0x00, 0x00, 0xCC, 0x41], veri);

        Assert.Equal(paket, sonuc);
    }

    [Fact]
    public void GeriBeslemePaketi_GecersizEnum_Reddedilmeli()
    {
        var paket = new GeriBeslemePaketi((CevapTipi)0xFF, 25.5f);

        Assert.Throws<ArgumentException>(() => GeriBeslemePaketSerilestiricisi.Serilestir(paket));

        byte[] veri = [0xFF, 0x00, 0x00, 0xCC, 0x41];

        Assert.Throws<ArgumentException>(() => GeriBeslemePaketSerilestiricisi.Deserilestir(veri));
    }

    [Fact]
    public void GeriBeslemePaketi_GecersizUzunluk_Reddedilmeli()
    {
        byte[] veri = [0x14, 0x00, 0x00];

        Assert.Throws<ArgumentException>(() => GeriBeslemePaketSerilestiricisi.Deserilestir(veri));
    }
    
    
    [Fact]
    public void GeriBeslemePaketi_EndToEnd_BasariliOlmali()
    {
        var orijinalPaket = new GeriBeslemePaketi(CevapTipi.Ayar1, 25.5f);

        var veri = GeriBeslemePaketSerilestiricisi.Serilestir(orijinalPaket);

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.GeriBeslemePaket, veri);

        var yakalayici = new PaketYakalayici();

        GeriBeslemePaketi? sonuc = null;

        yakalayici.PaketAlindi += alinanPaket =>
        {
            sonuc = GeriBeslemePaketSerilestiricisi.Deserilestir(alinanPaket.veri);
        };

        yakalayici.Besle(frame);
        
        Assert.True(sonuc.HasValue);
        Assert.Equal(orijinalPaket, sonuc.Value);

        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);

        Assert.Equal(10, frame.Length);
    }
}