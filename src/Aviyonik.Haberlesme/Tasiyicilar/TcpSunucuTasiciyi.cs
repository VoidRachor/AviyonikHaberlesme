using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

/// <summary>
/// TCP sunucu taşıyıcısını yönetir. Belirtilen port numarasında TCP sunucusu başlatır ve gelen bağlantıları kabul eder.
/// Aynı anda tek bir aktif istemciye bağlantı sağlar.
/// </summary>
public class TcpSunucuTasiciyi : IHaberlesmeTasiyici
{
    private TcpListener? _dinleyici;
    private TcpClient? _client;
    // Sunucunun istemci kabul alma ve veri alma döngülerinin çalışma ömrünü yönetir.
    private CancellationTokenSource? _tcpSunucuCts;
    private Task? _acceptTask;
    // Başlatma/durdurma işlemlerini sıralı olarak yönetir
    private readonly SemaphoreSlim _yasamDongusuKilidi = new(1, 1);
    // Aynı TCP bağlantısına yapılan veri gönderimlerini sıralı olarak yönetir
    private readonly SemaphoreSlim _veriGonderimKilidi = new(1, 1);
    private readonly int _port;
        
    public HaberlesmeDurumu Durum { get; private set; } = HaberlesmeDurumu.Durduruldu;
    public bool BagliMi => Durum == HaberlesmeDurumu.Baglandi;
    public event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    public event Action? OturumSonlandi;
    public VeriAktarimTuru VeriAktarimTuru => VeriAktarimTuru.Akis;
    
    // TCP dinleyicisinin dinlediği port numarasını alır.
    public int DinlenenPort => (_dinleyici?.LocalEndpoint as IPEndPoint)?.Port ?? throw new InvalidOperationException("Sunucu dinlenmiyor.");

    public TcpSunucuTasiciyi(int port)
    {
        _port = port;
    }

    /// <summary>
    /// TCP dinleyicisini başlatır ve asenkron istemci kabul döngüsünü başlatır.
    /// </summary>
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _yasamDongusuKilidi.WaitAsync(cancellationToken);
        try
        {
            if (Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException($"Sunucu bu durumda başlatılamaz. {Durum}");
            }

            try
            {
                _tcpSunucuCts = new CancellationTokenSource();
                _dinleyici = new TcpListener(IPAddress.Any, _port);
                _dinleyici.Start();

                Durum = HaberlesmeDurumu.Dinleniyor;
            
                // İstemci kabul döngüsü için ayrı bir lifetime token kullanır. Böylece BaslatAsync tamamlandıktan sonra da yeni bağlantılar kabul edilebilir.
                _acceptTask = IstemciKabulDongusuAsync(_tcpSunucuCts.Token);
            }
            catch (Exception)
            {
                _dinleyici?.Stop();
                _dinleyici = null;
                _tcpSunucuCts?.Dispose();
                _tcpSunucuCts = null;
                Durum = HaberlesmeDurumu.Durduruldu;
                throw;
            }
        }
        finally
        {
            _yasamDongusuKilidi.Release();
        }
    }

    /// <summary>
    /// Aktif TCP istemciye asenkron veri gönderir.
    /// </summary>
    public async Task GonderAsync(ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default)
    {
        await _veriGonderimKilidi.WaitAsync(cancellationToken);

        try
        {
            if (!BagliMi)
            {
                throw new InvalidOperationException("Taşıyıcı bağlı değil");
            }
            
            var client = _client;
            if (client == null)
            {
                throw new InvalidOperationException("Aktif TCP istemcisi bulunamadı");
            }

            var stream = client.GetStream();
            await stream.WriteAsync(veri, cancellationToken);
        }
        finally
        {
            _veriGonderimKilidi.Release();
        }
    }

    /// <summary>
    /// TCP sunucusunu kontrollü biçimde durdurur ve aktif soketleri kapatarak arka plan işlerin tamamlanmasını bekler.
    /// </summary>
    public async Task DurdurAsync()
    {
        await _yasamDongusuKilidi.WaitAsync();

        try
        {
            if (Durum == HaberlesmeDurumu.Durduruldu)
            {
                return;
            }
            
            Durum = HaberlesmeDurumu.Durduruluyor;

            try
            {
                _tcpSunucuCts?.Cancel();
                _dinleyici?.Stop();
                _client?.Dispose();

                if (_acceptTask != null)
                    await _acceptTask;
            }
            finally
            {
                _client?.Dispose();
                _dinleyici?.Stop();
                _tcpSunucuCts?.Dispose();
                
                _client = null;
                _dinleyici = null;
                _tcpSunucuCts = null;
                _acceptTask = null;

                Durum = HaberlesmeDurumu.Durduruldu;
            }
        }
        finally
        {
            _yasamDongusuKilidi.Release();
        }
    }
    
    public async ValueTask DisposeAsync()
    {
        await DurdurAsync();
    }
    
    /// <summary>
    /// Sunucu çalıştığı sürece TCP istemci bağlantılarını kabul eder.
    /// Her bağlantının veri alma işlemi tamamlandıktan sonra ilgili istemci kaynaklarnı temizleyerek dinlemeye devam eder
    /// </summary>
    private async Task IstemciKabulDongusuAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient? client = null;

                try
                {
                    client = await _dinleyici!.AcceptTcpClientAsync(cancellationToken);
                    _client = client;
                    Durum = HaberlesmeDurumu.Baglandi;

                    // Aktif istemcinin veri alma döngüsü bitmeden yeni istemci kabul edilmez
                    await VeriAlmaDongusuAsync(client, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (IOException) when (!cancellationToken.IsCancellationRequested)
                {
                }
                catch(SocketException) when (!cancellationToken.IsCancellationRequested && client != null)
                {
                }
                catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (SocketException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                finally
                {
                    client?.Dispose();
                    _client = null;
                    
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        Durum = HaberlesmeDurumu.Dinleniyor;
                    }

                    // Üst katmanın yarım kalmış TCP Paket durumunu sıfırlayabilmesi için
                    if (client != null)
                    {
                        OturumSonlandi?.Invoke();
                    }
                }
            }
        }
        catch (Exception)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Durum = HaberlesmeDurumu.Hata;
            }

            throw;
        }
    }
    
    /// <summary>
    /// Aktif TCP istemcisinden gelen byte akışını asenkron okur ve VeriAlindi olayını tetikler
    /// </summary>
    private async Task VeriAlmaDongusuAsync(TcpClient client, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        try
        {
            var networkStream = client.GetStream();

            while (!cancellationToken.IsCancellationRequested)
            {
                var bytesRead = await networkStream.ReadAsync(buffer, cancellationToken);
                if (bytesRead == 0)
                {
                    break;
                }
                
                // Buffer tekrardan kullanılıcağı için alınan verinin bir kopyası alınıyor.
                var veri = buffer.AsMemory(0, bytesRead).ToArray();

                VeriAlindi?.Invoke(veri);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal kapanış
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanış sırasında TcpClient dispose edildi.   
        }
        catch (IOException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanış sırasında socket kapandı.
        }
    }
}