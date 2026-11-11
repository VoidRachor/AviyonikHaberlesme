using KullaniciArayuzu.enums;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// bir otomasyon testinin çalıştırma bilgilerini planlanan adımlarını ve gerçekleşen adım sonuçlarını tutar.
/// </summary>
public sealed class TestCalistirmaSonucu
{
    private readonly List<TestAdimiSonucu> _adimSonuclari = [];
    
    public Guid CalistirmaId { get; } = Guid.NewGuid();
    
    public required string TestAdi { get; init; }

    public DateTimeOffset Baslangic { get; } = DateTimeOffset.Now;

    public DateTimeOffset? Bitis { get; private set; }

    public TestDurumu Durum { get; private set; } = TestDurumu.Çalışıyor;
    
    public IReadOnlyList<TestAdimiSonucu> AdimSonuclari => _adimSonuclari.AsReadOnly();

    public IReadOnlyList<TestAdimi> PlanlananAdimlar { get; init; } = [];

    public void AdimSonucuEkle(TestAdimiSonucu sonuc)
    {
        if (Durum != TestDurumu.Çalışıyor)
        {
            throw new InvalidOperationException("Test tamamlanmış");
        }
        
        _adimSonuclari.Add(sonuc);
    }

    public void Tamamla(TestDurumu durum)
    {
        if (Durum != TestDurumu.Çalışıyor)
        {
            throw new InvalidOperationException("Test tamamlanmış");
        }

        if (durum == TestDurumu.Çalışıyor)
        {
            throw new ArgumentException("Geçersiz bitiş durumu", nameof(durum));
        }
        
        Durum = durum;
        Bitis = DateTimeOffset.Now;
    }
}