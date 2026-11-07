using System.Buffers.Binary;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class GeriBeslemePaketSerilestiricisi
{
    private const int VeriUzunlugu = 5;
    
    public static byte[] Serilestir(GeriBeslemePaketi paket)
    {
        if (!Enum.IsDefined(typeof(CevapTipi), paket.CevapTipi))
        {
            throw new ArgumentException("Geçersiz cevap tipi");
        }
        
        var veri = new byte[VeriUzunlugu];
        veri[0] = (byte)paket.CevapTipi;
        BinaryPrimitives.WriteSingleLittleEndian(veri.AsSpan(1, 4), paket.CevapDegeri);
        
        return veri;
    }
    
    public static GeriBeslemePaketi Deserilestir(ReadOnlySpan<byte> veri)
    {
        if (veri.Length != VeriUzunlugu)
        {
            throw new ArgumentException("Geçersiz veri uzunluğu", nameof(veri));
        }
        
        var cevapTipi = (CevapTipi)veri[0];
        
        if (!Enum.IsDefined(typeof(CevapTipi), cevapTipi))
        {
            throw new ArgumentException("Geçersiz cevap tipi", nameof(veri));
        }
        
        var cevapDegeri = BinaryPrimitives.ReadSingleLittleEndian(veri.Slice(1, 4));
        
        return new GeriBeslemePaketi(cevapTipi, cevapDegeri);
    }
}