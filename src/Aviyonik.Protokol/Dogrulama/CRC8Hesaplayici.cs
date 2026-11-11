namespace Aviyonik.Protokol.Dogrulama;

/// <summary>
/// CRC-8/ATM Algoritmasını kullanarak veri bütünlüğü kontrolü için 8 bitlik CRC değeri hesaplar.
/// Polinom: 0x07 (x^8 + x^2 + x^1 + 1)
/// Başlangıç değer: 0x00
/// RefIn : false
/// RefOut: false
/// XorOut: 0x00
///
/// Gönderici ve alıcı tarafından aynı algoritmayla hesaplanır.
/// </summary>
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

