using System.Diagnostics;
using System.IO;
using System.Text.Json;
using KullaniciArayuzu.enums;

namespace KullaniciArayuzu.Loglama;

/// <summary>
/// JSONL formatında kaydedilmiş telemetri verilerini kayıtlar arasındaki zaman farklarını koruyarak yeniden oynatır.
/// </summary>
public sealed class TelemetriLogOynatici : IAsyncDisposable
{
    // Oynatma durumu aktif task ve zamanlama nesnelerine eşzamanlı erişimi korur.
    private readonly object _kilit = new();
    // Duraklatıldığında oynatma işçisini bekletir ve devam edildiğinde yeniden çalışmasına izin verir.
    private readonly ManualResetEventSlim _devamKapisi = new(true);
    // Oynatma işleminin iptalini yönetir.
    private CancellationTokenSource? _oynatmaCts;
    // Aktif oynatma işçisini temsil eder.
    private Task? _oynatmaTask;
    // Kaynaklar arasındakş bekleme süresini önler
    // Duraklatma sırasında durdurularak geçen sürenin oynatma zamanlamasına dahil edilmesi önlenir.
    private Stopwatch? _beklemeSaati;
    
    private OynatmaDurumu _durum = OynatmaDurumu.Durduruldu;
    private bool _disposed;

    /// <summary>
    /// Oynatma işleminin mevcut durumunu thread-safe biçimde alır.
    /// </summary>
    public OynatmaDurumu Durum {
        get
        {
            lock (_kilit)
            {
                return _durum;
            }
        }
    }
    /// <summary>
    /// Bir telemetri kaydı oynatma sırası geldiğinde tetiklenir.
    /// </summary>
    public event Action<TelemetriLogKaydi>? PaketOynatildi;
    /// <summary>
    /// Dosyadaki bütün kayıtlar normal şekilde oynatıldığında tetiklenir.
    /// </summary>
    public event Action? OynatmaTamamlandi;
    /// <summary>
    /// Dosya okuma, JSON ayrıştırma veya oynatma sırasında
    /// beklenmeyen bir hata oluştuğunda tetiklenir.
    /// </summary>
    public event Action<Exception>? OynatmaHatasi;

    /// <summary>
    /// Belirtilen JSONL dosyasının oynatılmasını başlatır.
    /// </summary>
    public Task BaslatAsync(string dosyaYolu)
    {
        lock (_kilit)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_durum != OynatmaDurumu.Durduruldu)
            {
                throw new InvalidOperationException("Oynatma zaten başlatılmış.");
            }

            if (!File.Exists(dosyaYolu))
            {
                throw new FileNotFoundException("Belirtilen dosya bulunamadı.", dosyaYolu);
            }
            
            _oynatmaCts = new CancellationTokenSource();
            _devamKapisi.Set();
            _durum = OynatmaDurumu.Oynatılıyor;
            
            var token = _oynatmaCts.Token;
            // Dosya okuma ve zamanlama beklemeleri UI thread i bloke etmesin diye ayrı bir iş parçacığına aktarılır.
            _oynatmaTask = Task.Run(() => OynatmaDongusu(dosyaYolu, token));
        }
        
        return Task.CompletedTask;
    }
    /// <summary>
    /// Oynatmayı duraklatır ve aktif zaman ölçümünü durdurur.
    /// </summary>
    public void Duraklat()
    {
        lock (_kilit)
        {
            if (_durum != OynatmaDurumu.Oynatılıyor)
            {
                return;
            }
            
            _durum = OynatmaDurumu.Duraklatıldı;
            
            _beklemeSaati?.Stop();
            _devamKapisi.Reset();
        }
    }
    /// <summary>
    /// Duraklatılmış oynatmayı kaldığı yerden devam ettirir.
    /// </summary>
    public void DevamEt()
    {
        lock (_kilit)
        {
            if (_durum != OynatmaDurumu.Duraklatıldı)
            {
                return;
            }
            
            _durum = OynatmaDurumu.Oynatılıyor;
            
            _beklemeSaati?.Start();
            _devamKapisi.Set();
        }
    }
    
    /// <summary>
    /// Aktif oynatmayı iptal eder ve oynatma işçisinin
    /// tamamlanmasını asenkron olarak bekler.
    /// </summary>
    public async Task DurdurAsync()
    {
        Task? task;
        lock (_kilit)
        {
            if (_durum == OynatmaDurumu.Durduruldu)
            {
                return;
            }
            
            _durum = OynatmaDurumu.Durduruluyor;
            
            _oynatmaCts?.Cancel();
            _devamKapisi.Set();
            
            task = _oynatmaTask;
        }
        
        if (task != null)
        {
            await task;
        }
    }

    /// <summary>
    /// JSONL dosyasını satır satır okuyarak kayıtları zaman
    /// damgalarına göre oynatır ve ilgili event leri tetikler.
    /// </summary>
    private void OynatmaDongusu(string dosyaYolu, CancellationToken cancellationToken)
    {
        var normalTamamlandi = false;

        try
        {
            DateTimeOffset? oncekiZaman = null;
            var satirNumarasi = 0;

            foreach (var satir in File.ReadLines(dosyaYolu))
            {
                cancellationToken.ThrowIfCancellationRequested();
                satirNumarasi++;

                TelemetriLogKaydi kayit;

                try
                {
                    kayit = JsonSerializer.Deserialize<TelemetriLogKaydi>(satir) ?? throw new InvalidDataException("Boş Log Kaydı");
                }
                catch (JsonException e)
                {
                    throw new InvalidDataException($"Satır {satirNumarasi} hatalı: {e.Message}", e);
                }

                if (oncekiZaman.HasValue)
                {
                    var gecikme = kayit.Zaman - oncekiZaman.Value;
                    
                    if (gecikme > TimeSpan.Zero)
                    {
                        GecikmeyiBekle(gecikme, cancellationToken);
                    }
                }

                OynatmaIzniniBekle(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                PaketOynatildi?.Invoke(kayit);
                oncekiZaman = kayit.Zaman;
            }

            normalTamamlandi = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            OynatmaHatasi?.Invoke(ex);
        }
        finally
        {
            lock (_kilit)
            {
                _beklemeSaati = null;
                
                _oynatmaCts?.Dispose();
                _oynatmaCts = null;
                _oynatmaTask = null;

                _devamKapisi.Set();
                _durum = OynatmaDurumu.Durduruldu;
            }
            
            if (normalTamamlandi)
            {
                OynatmaTamamlandi?.Invoke();
            }
        }
    }

    /// <summary>
    /// İki telemetri kaydı arasındaki gecikmeyi, duraklatma
    /// sürelerini hesaba katmadan bekler.
    /// </summary>
    private void GecikmeyiBekle(TimeSpan gecikme, CancellationToken cancellationToken)
    {
        var saat = new Stopwatch();

        lock (_kilit)
        {
            _beklemeSaati = saat;

            if (_durum == OynatmaDurumu.Oynatılıyor)
            {
                saat.Start();
            }
        }

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                bool duraklatildi;
                TimeSpan kalanSure;

                lock (_kilit)
                {
                    duraklatildi = _durum == OynatmaDurumu.Duraklatıldı;
                    
                    // Stopwatch duraklatma sırasında çalışmadığından
                    // kalan süre yalnızca aktif oynatma zamanına göre hesaplanır.
                    kalanSure = gecikme - saat.Elapsed;
                }

                if (duraklatildi)
                {
                    OynatmaIzniniBekle(cancellationToken);
                    continue;
                }
                
                if (kalanSure <= TimeSpan.Zero)
                {
                    break;
                }
                
                // En fazla 20 ms bekleyerek duraklatma ve iptal isteklerine kısa aralıklarla yanıt verilmesini sağlar.
                var beklemeMs = Math.Clamp((int)Math.Ceiling(kalanSure.TotalMilliseconds), 1, 20);

                if (cancellationToken.WaitHandle.WaitOne(beklemeMs))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
        finally
        {
            lock (_kilit)
            {
                if (ReferenceEquals(_beklemeSaati, saat))
                {
                    _beklemeSaati = null;
                }
            }
            saat.Stop();
        }
    }

    /// <summary>
    /// Oynatma duraklatılmışsa devam veya iptal sinyali gelene kadar bekler.
    /// </summary>
    private void OynatmaIzniniBekle(CancellationToken cancellationToken)
    {
        var beklemeNesneleri = new[]
        {
            cancellationToken.WaitHandle,
            _devamKapisi.WaitHandle
        };

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_kilit)
            {
                if (_durum != OynatmaDurumu.Duraklatıldı)
                {
                    return;
                }
            }
            
            var sonuc = WaitHandle.WaitAny(beklemeNesneleri);
            
            if (sonuc == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DurdurAsync();

        lock (_kilit)
        {
            if (_disposed)
            {
                return;
            }
            
            _disposed = true;
            _devamKapisi.Dispose();
        }
    }
}