using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// Haberleşme katmanından alınan telemetri ve geri besleme paketlerini otomasyon testlerine event aracılığıyla bildirir.
/// </summary>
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