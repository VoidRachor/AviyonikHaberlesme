using KullaniciArayuzu.enums;

namespace KullaniciArayuzu.Otomasyon;

public sealed class TestCalistirmaSonucu
{
    private readonly List<TestAdimiSonucu> _adimSonuclari = [];
    
    public Guid CalistirmaId { get; } = Guid.NewGuid();
    
    public required string TestAdi { get; init; }

    public DateTimeOffset Baslangic { get; } = DateTimeOffset.Now;

    public DateTimeOffset? Bitis { get; private set; }

    public TestDurumu Durum { get; private set; } = TestDurumu.Calisiyor;
    
    public IReadOnlyList<TestAdimiSonucu> AdimSonuclari => _adimSonuclari.AsReadOnly();

    public IReadOnlyList<TestAdimi> PlanlananAdimlar { get; init; } = Array.Empty<TestAdimi>();

    public void AdimSonucuEkle(TestAdimiSonucu sonuc)
    {
        if (Durum != TestDurumu.Calisiyor)
        {
            throw new InvalidOperationException("Test tamamlanmis");
        }
        
        _adimSonuclari.Add(sonuc);
    }

    public void Tamamla(TestDurumu durum)
    {
        if (Durum != TestDurumu.Calisiyor)
        {
            throw new InvalidOperationException("Test tamamlanmis");
        }

        if (durum == TestDurumu.Calisiyor)
        {
            throw new ArgumentException("Gecersiz bitis durumu", nameof(durum));
        }
        
        Durum = durum;
        Bitis = DateTimeOffset.Now;
    }
}