using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using KullaniciArayuzu.enums;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// Otomasyon test senaryosundakı adımları sıralı olarak çalıştırır ve her adımın sonucu değerlendirilir.
/// </summary>
public sealed class TestYurutucu
{
    private readonly TestPaketGozlemcisi _gozlemci;
    // UI kontrolünün çalıştırılmasını dış katmana devreder. Test yürütücüsü WPF kontrol implementasyonlarına bağlı değildir.
    private readonly Func<TestAdimi, CancellationToken, Task> _kontrolCalistir;
    // Tamamlanmış sinyal testin başlangıçta duraklatılmış olmasını sağlar.
    private TaskCompletionSource _devamSinyali = TamamlanmisSinyal();
    
    public event Action<TestAdimiSonucu>? AdimTamamlandi;
    
    public TestYurutucu(TestPaketGozlemcisi gozlemci, Func<TestAdimi, CancellationToken, Task> kontrolCalistir)
    {
        _gozlemci = gozlemci;
        _kontrolCalistir = kontrolCalistir;
    }

    public async Task<TestCalistirmaSonucu> CalistirAsync(TestSenaryosu senaryo, CancellationToken cancellationToken = default)
    {
        var sonuc = new TestCalistirmaSonucu
        {
            TestAdi = senaryo.TestAdi,
            PlanlananAdimlar = senaryo.Adimlar.ToArray()
        };

        try
        {
            foreach (var adim in senaryo.Adimlar)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                await DuraklatmaKontrolAsync(cancellationToken);
                
                var baslangic = DateTimeOffset.Now;

                try
                {
                    switch (adim.Tip)
                    {
                        case "HaberlesmeKontrol":
                            await HaberlesmeKontrolAsync(adim, cancellationToken);
                            break;
                        case "KomutGonder":
                        case "AyarGonder":
                            await KomutVeyaAyarTestAsync(adim, cancellationToken);
                            break;
                        default:
                            throw new InvalidOperationException($"Test adımı tipi '{adim.Tip}' desteklenmiyor.");
                    }
                    
                    var adimSonucu = new TestAdimiSonucu(adim.Id, adim.Aciklama, true, "Test başarılı", baslangic, DateTimeOffset.Now);
                    
                    sonuc.AdimSonucuEkle(adimSonucu);
                    AdimTamamlandi?.Invoke(adimSonucu);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    var adimSonuc = new TestAdimiSonucu(adim.Id, adim.Aciklama, false, ex.Message, baslangic, DateTimeOffset.Now);
                    sonuc.AdimSonucuEkle(adimSonuc);
                    AdimTamamlandi?.Invoke(adimSonuc);
                }
            }
            
            var genelDurum = sonuc.AdimSonuclari.All(x => x.Basarili) 
                ? TestDurumu.Başarılı
                : TestDurumu.Başarısız;
            
            sonuc.Tamamla(genelDurum);
        }
        catch (OperationCanceledException)when (cancellationToken.IsCancellationRequested)
        {
            sonuc.Tamamla(TestDurumu.IptalEdildi);
        }
        catch
        {
            sonuc.Tamamla(TestDurumu.Başarısız);
            throw;
        }
        
        return sonuc;
    }

    private async Task HaberlesmeKontrolAsync(TestAdimi adim, CancellationToken cancellationToken)
    {
        var beklenen = adim.BeklenenPaketler ?? throw new InvalidOperationException("Beklenen paketler belirtilmemiş.");
        
        var alinan = new HashSet<PaketKimligi>();
        
        var tamamlandi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void PaketAlindi(PaketKimligi kimlik)
        {
            lock (alinan)
            {
                alinan.Add(kimlik);

                //Beklenen tüm paket kimlikleri gözlemlendiğinde test tamamlanır.
                if (beklenen.All(id => alinan.Contains((PaketKimligi)id)))
                {
                    tamamlandi.TrySetResult();
                }
            }
        }

        _gozlemci.TelemetriAlindi += PaketAlindi;

        try
        {
            await tamamlandi.Task.WaitAsync(TimeSpan.FromMilliseconds(adim.ZamanAsimiMs), cancellationToken);
        }
        finally
        {
            
            _gozlemci.TelemetriAlindi -= PaketAlindi;
        }
    }
    
    private async Task KomutVeyaAyarTestAsync(TestAdimi adim, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(adim.AutomationId))
        {
            throw new InvalidOperationException("AutomationId belirtilmemiş.");
        }

        var beklenen = adim.BeklenenGeriBesleme ?? throw new InvalidOperationException("Beklenen geri besleme belirtilmemiş.");
        
        var tamamlandi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void GeriBeslemeAlindi(GeriBeslemePaketi paket)
        {
            if (paket.CevapTipi == beklenen.CevapTipi && paket.CevapDegeri == beklenen.CevapDegeri)
            {
                tamamlandi.TrySetResult();
            }
        }
        
        _gozlemci.GeriBeslemeAlindi += GeriBeslemeAlindi;

        try
        {
            await _kontrolCalistir(adim, cancellationToken);
            // Beklenen geri besleme gelene zaman aşımı oluşana veya işlem iptal edilene kadar bekenir.
            await tamamlandi.Task.WaitAsync(TimeSpan.FromMilliseconds(adim.ZamanAsimiMs), cancellationToken);
        }
        finally
        {
            _gozlemci.GeriBeslemeAlindi -= GeriBeslemeAlindi;
        }
    }
    
    private static TaskCompletionSource TamamlanmisSinyal()
    {
        var sinyal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        
        sinyal.SetResult();
        return sinyal;
    }
    /// <summary>
    /// Test yürütmesini bir sonraki adıma geçmeden önce duraklatır.
    /// </summary>
    public void Duraklat()
    {
        if (!(_devamSinyali.Task.IsCompleted))
        {
            return;
        }
        
        _devamSinyali = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    /// <summary>
    /// Duraklatılmış test yürütmesinin devam etmesini sağlar.
    /// </summary>
    public void DevamEt()
    {
        _devamSinyali.TrySetResult();
    }
    
    private async Task DuraklatmaKontrolAsync(CancellationToken cancellationToken) => await _devamSinyali.Task.WaitAsync(cancellationToken);
}