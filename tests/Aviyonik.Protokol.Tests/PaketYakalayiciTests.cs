using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;

namespace Aviyonik.Protokol.Tests;

public class PaketYakalayiciTests
{
    [Fact]
    public void Besle_GecerliPaket_PaketiYakalayabilmeli()
    {
        var yakalayici = new PaketYakalayici();

        AlinanPaket? alinanPaket = null;

        yakalayici.PaketAlindi += paket =>
        {
            alinanPaket = paket;
        };

        byte[] payload = [0x07];

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, payload);

        yakalayici.Besle(frame);

        Assert.NotNull(alinanPaket);
        Assert.Equal(PaketKimligi.KomutPaket, alinanPaket.kimlik);
        Assert.Equal(payload, alinanPaket.veri);

        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void Besle_ParcaliGelenPaket_TamamlandigindaYakalayabilmeli()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        yakalayici.Besle(frame.AsSpan(0, 2));

        Assert.Empty(paketler);

        yakalayici.Besle(frame.AsSpan(2, 3));

        Assert.Empty(paketler);

        yakalayici.Besle(frame.AsSpan(5));

        Assert.Single(paketler);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
    }
    
    [Fact]
    public void Besle_ArkaArkayaIkiPaket_IkisiniDeYakalayabilmeli()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var birinci = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        var ikinci = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x08]);

        var veri = birinci.Concat(ikinci).ToArray();

        yakalayici.Besle(veri);

        Assert.Equal(2, paketler.Count);
        Assert.Equal(2, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void Besle_HataliCrcSonrasiGecerliPaket_Toparlanabilmeli()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var bozuk = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        bozuk[^1] ^= 0xFF;

        var gecerli = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x08]);

        yakalayici.Besle(bozuk.Concat(gecerli).ToArray());

        Assert.Single(paketler);
        Assert.Equal((byte)0x08, paketler[0].veri[0]);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(1, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void Besle_PayloadIcindekiSyncByte_PaketiBozmamali()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var payload = new byte[15];
        payload[0] = 0xA9;
        payload[1] = 0xE9;
        payload[2] = 0xA9;

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.HaberlesmePaket1, payload);

        yakalayici.Besle(frame);

        Assert.Single(paketler);
        Assert.Equal(payload, paketler[0].veri);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void Besle_GecersizKimlikVeUzunluk_SayaciArtirmali()
    {
        var yakalayici = new PaketYakalayici();

        yakalayici.Besle([0xA9, 0xE9, 0x09]);

        Assert.Equal(1, yakalayici.GecersizPaketSayisi);

        yakalayici.Besle([0xA9, 0xE9, 0x03, 0x14]);

        Assert.Equal(2, yakalayici.GecersizPaketSayisi);
        Assert.Equal(0, yakalayici.GecerliPaketSayisi);
    }
    
    [Fact]
    public void Sifirla_YarimPaketSonrasi_YeniPaketiYakalayabilmeli()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var ilkPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        // İlk TCP bağlantısından yalnızca 4 byte geldi.
        yakalayici.Besle(ilkPaket.AsSpan(0, 4));

        Assert.Empty(paketler);
        Assert.Equal(0, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);

        // TCP bağlantısı sonlandı.
        yakalayici.Sifirla();

        // Yeni TCP bağlantısından tam paket geldi.
        var ikinciPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x0D]);

        yakalayici.Besle(ikinciPaket);

        Assert.Single(paketler);
        Assert.Equal(PaketKimligi.KomutPaket, paketler[0].kimlik);
        Assert.Equal([0x0D], paketler[0].veri);

        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void DatagramiSonlandir_EksikPaket_GecersizSayaciArtirmali()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        // CRC byte'ı eksik.
        yakalayici.Besle(frame.AsSpan(0, frame.Length - 1));
        yakalayici.DatagramiSonlandir();

        Assert.Empty(paketler);
        Assert.Equal(0, yakalayici.GecerliPaketSayisi);
        Assert.Equal(1, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void DatagramiSonlandir_IkiDatagramaBolunenPaket_Birlestirilmemeli()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        // İlk datagram: başlık + payload, CRC eksik.
        yakalayici.Besle(frame.AsSpan(0, frame.Length - 1));
        yakalayici.DatagramiSonlandir();

        // İkinci datagram: yalnızca kalan CRC byte'ı.
        yakalayici.Besle(frame.AsSpan(frame.Length - 1));
        yakalayici.DatagramiSonlandir();

        Assert.Empty(paketler);
        Assert.Equal(0, yakalayici.GecerliPaketSayisi);
        Assert.Equal(1, yakalayici.GecersizPaketSayisi);
    }
    
    [Fact]
    public void DatagramiSonlandir_TamPaket_GecersizSayaciArtirmamali()
    {
        var yakalayici = new PaketYakalayici();
        var paketler = new List<AlinanPaket>();

        yakalayici.PaketAlindi += paketler.Add;

        var frame = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        yakalayici.Besle(frame);
        yakalayici.DatagramiSonlandir();

        Assert.Single(paketler);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.Equal(0, yakalayici.GecersizPaketSayisi);
    }
    
}