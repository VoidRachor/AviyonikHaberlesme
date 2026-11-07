using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class PaketSerilestiricisi
{
    public static byte[] Serilestir(PaketKimligi paketKimligi, ReadOnlySpan<byte> paket)
    {
        if (paket.Length > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(paket), "Paket boyutu byte.MaxValue'dan büyük olamaz.");
        }
        
        var paketUzunlugu = PaketBasligi.BaslikUzunlugu + paket.Length + PaketBasligi.CrcUzunlugu;
        var serilestirilmisPaket = new byte[paketUzunlugu];

        serilestirilmisPaket[0] = PaketBasligi.Senkron1;
        serilestirilmisPaket[1] = PaketBasligi.Senkron2;
        serilestirilmisPaket[2] = (byte)paketKimligi;
        serilestirilmisPaket[3] = (byte)paket.Length;

        paket.CopyTo(serilestirilmisPaket.AsSpan(PaketBasligi.BaslikUzunlugu));

        var crc = Dogrulama.CRC8Hesaplayici.Hesapla(serilestirilmisPaket.AsSpan(0, paketUzunlugu - 1));
        serilestirilmisPaket[paketUzunlugu - 1] = crc;

        return serilestirilmisPaket;
    }
}