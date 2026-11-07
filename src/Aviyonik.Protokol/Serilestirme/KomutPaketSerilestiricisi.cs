using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class KomutPaketSerilestiricisi
{
    private const int VeriUzunlugu = 1;
    
    public static byte[] Serilestir(KomutPaketi paket)
    {
        if (!Enum.IsDefined(typeof(KomutTipi), paket.KomutTipi))
        {
            throw new ArgumentException("Geçersiz komut tipi");
        }
        
        var veri = new byte[VeriUzunlugu];
        veri[0] = (byte)paket.KomutTipi;
        
        return veri;
    }
    
    public static KomutPaketi Deserilestir(ReadOnlySpan<byte> veri)
    {
        if (veri.Length != VeriUzunlugu)
        {
            throw new ArgumentException("Geçersiz veri uzunluğu", nameof(veri));
        }
        
        var komutTipi = (KomutTipi)veri[0];

        if (!Enum.IsDefined(typeof(KomutTipi), komutTipi))
        {
            throw new ArgumentException("Geçersiz komut tipi", nameof(veri));
        }
        
        return new KomutPaketi(komutTipi);
    }   
}