using System.Buffers.Binary;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class AyarPaketSerilestiricisi
{
    private const int VeriUzunlugu = 5;

    public static byte[] Serilestir(AyarPaketi paket)
    {
        if (!Enum.IsDefined(typeof(AyarTipi), paket.AyarTipi))
        {
            throw new ArgumentException("Geçersiz ayar tipi");
        }
        
        var veri = new byte[VeriUzunlugu];
        
        veri[0] = (byte)paket.AyarTipi;
        BinaryPrimitives.WriteSingleLittleEndian(veri.AsSpan(1, 4), paket.Deger);
        
        return veri;
    }
    
    public static AyarPaketi Deserilestir(ReadOnlySpan<byte> veri)
    {
        if (veri.Length != VeriUzunlugu)
        {
            throw new ArgumentException("Geçersiz veri uzunluğu", nameof(veri));
        }
        
        var ayarTipi = (AyarTipi)veri[0];
        
        if (!Enum.IsDefined(typeof(AyarTipi), ayarTipi))
        {
            throw new ArgumentException("Geçersiz ayar tipi", nameof(ayarTipi));
        }
        
        var deger = BinaryPrimitives.ReadSingleLittleEndian(veri.Slice(1, 4));
        
        return new AyarPaketi(ayarTipi, deger);
    }   
}