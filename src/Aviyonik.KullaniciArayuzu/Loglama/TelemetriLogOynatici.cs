using System.Diagnostics;
using System.IO;
using System.Text.Json;
using KullaniciArayuzu.enums;

namespace KullaniciArayuzu.Loglama;

public sealed class TelemetriLogOynatici : IAsyncDisposable
{
    private readonly object _kilit = new();

    private readonly ManualResetEventSlim _devamKapisi = new(true);

    private CancellationTokenSource? _oynatmaCts;
    private Task? _oynatmaTask;

    private Stopwatch? _beklemeSaati;
    
    private OynatmaDurumu _durum = OynatmaDurumu.Durduruldu;
    private bool _disposed;

    public OynatmaDurumu Durum {
        get
        {
            lock (_kilit)
            {
                return _durum;
            }
        }
    }
    
    public event Action<TelemetriLogKaydi>? PaketOynatildi;
    public event Action? OynatmaTamamlandi;
    public event Action<Exception>? OynatmaHatasi;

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
            _durum = OynatmaDurumu.Oynatiliyor;
            
            var token = _oynatmaCts.Token;
            _oynatmaTask = Task.Run(() => OynatmaDongusu(dosyaYolu, token));
        }
        
        return Task.CompletedTask;
    }

    public void Duraklat()
    {
        lock (_kilit)
        {
            if (_durum != OynatmaDurumu.Oynatiliyor)
            {
                return;
            }
            
            _durum = OynatmaDurumu.Duraklatildi;
            
            _beklemeSaati?.Stop();
            _devamKapisi.Reset();
        }
    }

    public void DevamEt()
    {
        lock (_kilit)
        {
            if (_durum != OynatmaDurumu.Duraklatildi)
            {
                return;
            }
            
            _durum = OynatmaDurumu.Oynatiliyor;
            
            _beklemeSaati?.Start();
            _devamKapisi.Set();
        }
    }
    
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
                    kayit = JsonSerializer.Deserialize<TelemetriLogKaydi>(satir) ??
                            throw new InvalidDataException("Bos Log Kaydi");
                }
                catch (JsonException e)
                {
                    throw new InvalidDataException($"Satir {satirNumarasi} hatali: {e.Message}", e);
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

    private void GecikmeyiBekle(TimeSpan gecikme, CancellationToken cancellationToken)
    {
        var saat = new Stopwatch();

        lock (_kilit)
        {
            _beklemeSaati = saat;

            if (_durum == OynatmaDurumu.Oynatiliyor)
            {
                saat.Start();
            }
        }

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                bool duraklaatildi;
                TimeSpan kalanSure;

                lock (_kilit)
                {
                    duraklaatildi = _durum == OynatmaDurumu.Duraklatildi;
                    
                    kalanSure = gecikme - saat.Elapsed;
                }

                if (duraklaatildi)
                {
                    OynatmaIzniniBekle(cancellationToken);
                    continue;
                }
                
                if (kalanSure <= TimeSpan.Zero)
                {
                    break;
                }
                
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
                if (_durum != OynatmaDurumu.Duraklatildi)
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