using System.Buffers.Binary;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class HaberlesmePaket2Serilestiricisi
{
    private const int VeriUzunlugu = 20;

    public static byte[] Serilestir(Haberlesme2Paketi paket)
    {
        var veri = new byte[VeriUzunlugu];
        
        veri[0] = paket.Alan1;
        veri[1] = paket.Alan2;
        BinaryPrimitives.WriteInt16LittleEndian(veri.AsSpan(2,2), paket.Alan3);
        BinaryPrimitives.WriteInt32LittleEndian(veri.AsSpan(4,4), paket.Alan4);
        BinaryPrimitives.WriteUInt32LittleEndian(veri.AsSpan(8,4), paket.Alan5);        
        BinaryPrimitives.WriteDoubleLittleEndian(veri.AsSpan(12,8), paket.Alan6);
        
        return veri;
    }

    public static Haberlesme2Paketi Deserilestir(ReadOnlySpan<byte> veri)
    {
        if (veri.Length != VeriUzunlugu)
        {
            throw new ArgumentException("Veri boyutu uygun değil", nameof(veri));
        }
        
        var alan1 = veri[0];
        var alan2 = veri[1];
        var alan3 = BinaryPrimitives.ReadInt16LittleEndian(veri.Slice(2,2));
        var alan4 = BinaryPrimitives.ReadInt32LittleEndian(veri.Slice(4,4));
        var alan5 = BinaryPrimitives.ReadUInt32LittleEndian(veri.Slice(8,4));
        var alan6 = BinaryPrimitives.ReadDoubleLittleEndian(veri.Slice(12,8));
        
        return new Haberlesme2Paketi(alan1, alan2, alan3, alan4, alan5, alan6);
    }
}