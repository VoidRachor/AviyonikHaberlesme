namespace Aviyonik.Protokol.Dogrulama;

public static class CRC8Hesaplayici
{
    private const byte Polinom = 0x07;

    public static byte Hesapla(ReadOnlySpan<byte> veri)
    {
        //CRC-8/ATM Algoritması
        byte crc = 0x00;
        foreach (var b in veri)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                if ((crc & 0x80) != 0)
                {
                    crc = (byte)((crc << 1) ^ Polinom);
                }
                else
                {
                    crc <<= 1;
                }
            }
        }
        return crc;
    }
}

