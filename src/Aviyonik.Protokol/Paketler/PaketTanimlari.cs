using Aviyonik.Protokol.enums;

namespace Aviyonik.Protokol.Paketler;

public static class PaketTanimlari
{
    public static byte VeriUzunlugu(PaketKimligi kimlik)
    {
        return kimlik switch
        {
            PaketKimligi.HaberlesmePaket1 => 15,
            PaketKimligi.HaberlesmePaket2 => 20,
            PaketKimligi.AyarPaket => 5,
            PaketKimligi.KomutPaket => 1,
            PaketKimligi.GeriBeslemePaket => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(kimlik), kimlik, null)
        };
    }
}