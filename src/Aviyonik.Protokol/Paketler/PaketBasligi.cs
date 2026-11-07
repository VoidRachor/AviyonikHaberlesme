namespace Aviyonik.Protokol.Paketler;

public static class PaketBasligi
{
    public const byte Senkron1 = 0xA9; //169 equals 0xA9
    public const byte Senkron2 = 0xE9; //233 equals 0xE9

    public const int BaslikUzunlugu = 4;
    public const int CrcUzunlugu = 1;
    public const int MinimumPaketUzunlugu = BaslikUzunlugu + CrcUzunlugu;   
}