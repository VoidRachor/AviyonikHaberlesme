using System.IO;
using System.Text.Json;
using System.Threading.Channels;

namespace KullaniciArayuzu.Loglama;

/// <summary>
/// Telemetri log kayıtlarını asenkron olarak JSON Lines formatında kaydeder.
/// </summary>
public class TelemetriLogKaydedici : IAsyncDisposable
{
    // Disk yazma işlemlerini telemetri üretiminden ayıran kuyruk.
    private Channel<TelemetriLogKaydi>? _kanal;
    // Başlatma ve durdurma işlemlerinin eşzamanlı çalışmasını önler.
    private readonly SemaphoreSlim _yasamDongusuKilidi = new(1, 1);
    // Kuyruktaki kayıtları sırayla dosyaya yazan asenkron işlemi temsil eder.
    private Task? _yazmaTask;
    private StreamWriter? _yazici;
    /// <summary>
    /// Yeni telemetri kayıtlarının kabul edilip edilmediğini belirtir.
    /// </summary>
    public bool KayitAktif { get; private set; }
    public string? DosyaYolu { get; private set; }

    /// <summary>
    /// Yeni bir telemetri log dosyası oluşturur ve bounded kayıt kuyruğunu hazırlar ve asenkron yazma döngüsünü başlatır.
    /// </summary>
    public async Task BaslatAsync()
    {
        await _yasamDongusuKilidi.WaitAsync();
        try
        {
            if (KayitAktif)
            {
                return;
            }

            var klasor = DosyaYollari.LogKlasoru;
            Directory.CreateDirectory(klasor);

            var dosyaAdi = $"telemetri_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{Guid.NewGuid():N}.jsonl";
            
            var dosyaYolu = Path.Combine(klasor, dosyaAdi);

            StreamWriter? yazici = null;
            try
            {
                yazici = new StreamWriter(new FileStream(dosyaYolu, FileMode.CreateNew, FileAccess.Write, FileShare.Read, bufferSize: 8192, useAsync: true));
                // Bellek kullanımını sınırlamak için maksimum 4096 kayıt tutulur.
                // Birden fazla üretici kayıt ekleyebilir dosyaya yazma işlemini yalnızca tek tüketici gerçekleştirebilir.
                var kanal = Channel.CreateBounded<TelemetriLogKaydi>(new BoundedChannelOptions(4096)
                {
                    SingleReader = true,
                    SingleWriter = false,
                    FullMode = BoundedChannelFullMode.Wait
                });
                
                _yazici = yazici;
                _kanal = kanal;
                DosyaYolu = dosyaYolu;
                
                _yazmaTask = YazmaDongusuAsync(kanal.Reader);
                
                KayitAktif = true;
            }
            catch (Exception)
            {
                if (yazici != null)
                {
                    await yazici.DisposeAsync();
                }

                _yazici = null;
                _kanal = null;
                _yazmaTask = null;
                DosyaYolu = null;
                KayitAktif = false;

                throw;
            }
        }
        finally
        {
            _yasamDongusuKilidi.Release();
        }
    }

    /// <summary>
    /// Telemetri kaydını disk yazma kuyruğuna eklemeyi dener.
    /// </summary>
    public bool Kaydet(TelemetriLogKaydi kayit)
    {
        if (!KayitAktif)
        {
            return false;
        }

        var kanal = _kanal;
        var yazmaTask = _yazmaTask;

        if (kanal == null || yazmaTask == null)
        {
            return false;
        }

        if (yazmaTask.IsFaulted || yazmaTask.IsCanceled)
        {
            return false;
        }

        return kanal.Writer.TryWrite(kayit);
    }

    // Yeni kayıt kabulünü durdurur kuyruktaki kayırların yazılmasını bekler ve dosya kaynaklarını kapatır
    public async Task DurdurAsync()
    {
        await _yasamDongusuKilidi.WaitAsync();
        try
        {
            if (!KayitAktif)
            {
                return;
            }

            KayitAktif = false;
            var kanal = _kanal;
            var yazmaTask = _yazmaTask;
            var yazici = _yazici;

            try
            {
                kanal?.Writer.TryComplete();

                if (yazmaTask != null)
                {
                    await yazmaTask;
                }
            }
            finally
            {
                try
                {
                    if (yazici != null)
                    {
                        await yazici.DisposeAsync();
                    }
                }
                finally
                {
                    _yazici = null;
                    _kanal = null;
                    _yazmaTask = null;
                }
            }
        }
        finally
        {
            _yasamDongusuKilidi.Release();
        }
    }
    
    /// <summary>
    /// Channel üzerinden alınan telemetri kayıtlarını sıralya JSONL formatında dosyaya yazar
    /// </summary>
    private async Task YazmaDongusuAsync(ChannelReader<TelemetriLogKaydi> okuyucu)
    {
        var yazici = _yazici ?? throw new InvalidOperationException("Log yazıcısı başlatılmamış.");
        await foreach (var kayit in okuyucu.ReadAllAsync())
        {
            var json = JsonSerializer.Serialize(kayit);
            await yazici.WriteLineAsync(json);
        }
        await yazici.FlushAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await DurdurAsync();
        _yasamDongusuKilidi.Dispose();
    }
}