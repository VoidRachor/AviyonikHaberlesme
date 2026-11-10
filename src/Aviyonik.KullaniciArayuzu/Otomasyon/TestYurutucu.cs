using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace KullaniciArayuzu.Otomasyon;

public sealed class TestYurutucu
{
    private readonly TestPaketGozlemcisi _gozlemci;
    
    private readonly Func<string, CancellationToken, Task> _kontrolCalistir;

    private TaskCompletionSource _devamSinyali = TamamlanmisSinyal();
    
    public event Action<TestAdimiSonucu>? AdimTamamlandi;
    
    public TestYurutucu(TestPaketGozlemcisi gozlemci, Func<string, CancellationToken, Task> kontrolCalistir)
    {
        _gozlemci = gozlemci;
        _kontrolCalistir = kontrolCalistir;
    }

    public async Task<IReadOnlyList<TestAdimiSonucu>> CalistirAsync(TestSenaryosu senaryo, CancellationToken cancellationToken = default)
    {
        var sonuclar = new List<TestAdimiSonucu>();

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

                var sonuc = new TestAdimiSonucu(adim.Id, adim.Aciklama, true, "Test basarili", baslangic, DateTimeOffset.Now);
                
                sonuclar.Add(sonuc);
                AdimTamamlandi?.Invoke(sonuc);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var sonuc = new TestAdimiSonucu(adim.Id, adim.Aciklama, false, ex.Message, baslangic, DateTimeOffset.Now);
                sonuclar.Add(sonuc);
                AdimTamamlandi?.Invoke(sonuc);
            }
        }
        return sonuclar;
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
            await _kontrolCalistir(adim.AutomationId, cancellationToken);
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

    public void Duraklat()
    {
        if (!(_devamSinyali.Task.IsCompleted))
        {
            return;
        }
        
        _devamSinyali = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void DevamEt()
    {
        _devamSinyali.TrySetResult();
    }
    
    private async Task DuraklatmaKontrolAsync(CancellationToken cancellationToken) => await _devamSinyali.Task.WaitAsync(cancellationToken);
}