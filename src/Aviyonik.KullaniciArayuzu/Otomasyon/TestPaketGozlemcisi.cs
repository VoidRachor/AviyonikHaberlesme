using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace KullaniciArayuzu.Otomasyon;

public sealed class TestPaketGozlemcisi
{
    public event Action<PaketKimligi>? TelemetriAlindi;
    public event Action<GeriBeslemePaketi>? GeriBeslemeAlindi;
    
    public void TelemetriBildir(PaketKimligi kimlik)
    {
        TelemetriAlindi?.Invoke(kimlik);
    }
    public void GeriBeslemeBildir(GeriBeslemePaketi paket) => GeriBeslemeAlindi?.Invoke(paket);
}