using System.Buffers.Binary;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Serilestirme;

public static class HaberlesmePaket1Serilestiricisi
{
    private const int VeriUzunlugu = 15;

    public static byte[] Serilestir(Haberlesme1Paketi paket)
    {
        var veri = new byte[VeriUzunlugu];

        veri[0] = paket.Alan1;
        veri[1] = paket.Alan2;
        veri[2] = paket.Alan3;
        BinaryPrimitives.WriteInt16LittleEndian(veri.AsSpan(3,2), paket.Alan4);
        BinaryPrimitives.WriteInt16LittleEndian(veri.AsSpan(5,2), paket.Alan5);
        var alan6Bits = BitConverter.SingleToInt32Bits(paket.Alan6);
        BinaryPrimitives.WriteInt32LittleEndian(veri.AsSpan(7, 4), alan6Bits);
        var alan7Bits = BitConverter.SingleToInt32Bits(paket.Alan7);
        BinaryPrimitives.WriteInt32LittleEndian(veri.AsSpan(11, 4), alan7Bits);
        
        return veri;
    }
    
    public static Haberlesme1Paketi Deserilestir(ReadOnlySpan<byte> veri)
    {
        if (veri.Length != VeriUzunlugu)
            throw new ArgumentException("Veri boyutu uygun değil", nameof(veri));
        
        var alan1 = veri[0];
        var alan2 = veri[1];
        var alan3 = veri[2];
        var alan4 = BinaryPrimitives.ReadInt16LittleEndian(veri.Slice(3,2));
        var alan5 = BinaryPrimitives.ReadInt16LittleEndian(veri.Slice(5,2));
        var alan6 = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(veri.Slice(7, 4)));
        var alan7 = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(veri.Slice(11, 4)));
        
        return new Haberlesme1Paketi(alan1, alan2, alan3, alan4, alan5, alan6, alan7);
    }
}