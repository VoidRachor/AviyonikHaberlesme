using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

/// <summary>
/// TCP istemci bağlantısını ve asenkron veri alışverisini yönetir.
/// </summary>
public class TcpIstemciTasiyici : IHaberlesmeTasiyici
{
    private TcpClient? _client;
    // Veri alma döngüsünün çalışma ömrü taşıyıca aittir
    private CancellationTokenSource? _tcpIstemciCts;
    private Task? _receiveTask;
    
    // Başlatma/durdurma işlemlerini sıralı olarak yönetir
    private readonly SemaphoreSlim _yasamDongusuKilidi = new(1, 1);
    // Aynı TCP stream üzerine eşzamanlı yazma işlemlerini sıralar
    private readonly SemaphoreSlim _veriGonderimKilidi = new(1, 1);

    private readonly string _host;
    private readonly int _port;
    
    public HaberlesmeDurumu Durum { get; private set; } = HaberlesmeDurumu.Durduruldu;
    public bool BagliMi => Durum == HaberlesmeDurumu.Baglandi;
    public event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    public event Action? OturumSonlandi;
    public VeriAktarimTuru VeriAktarimTuru => VeriAktarimTuru.Akis;
    
    public TcpIstemciTasiyici(string host, int port)
    {
        _host = host;
        _port = port;
    }
    
    /// <summary>
    /// TCP sunucuna bağlanır ve bağlantı başarılı olduğunda asenkron veri alma döngüsünü başlatır
    /// </summary>
    /// <param name="cancellationToken">
    /// Bağlantı kurulma işlemini iptal etmek için kullanılır
    /// </param>
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _yasamDongusuKilidi.WaitAsync(cancellationToken);
        try
        {
            if (Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException("Haberleşme taşıyıcı zaten çalışıyor.");
            }

            Durum = HaberlesmeDurumu.Baglaniyor;
            try
            {
                _client = new TcpClient();
                _tcpIstemciCts = new CancellationTokenSource();
                await _client.ConnectAsync(_host, _port, cancellationToken);

                Durum = HaberlesmeDurumu.Baglandi;
                
                // Veri alma döngüsü için ayrı bir lifetime token kullanır. Böylece başlatma isteğinin iptali başarılı bağlantıyı sonlandırmaz.
                _receiveTask = VeriAlmaDongusuAsync(_client, _tcpIstemciCts.Token);
            }
            catch (Exception)
            {
                _client?.Dispose();
                _tcpIstemciCts?.Dispose();
                
                _client = null;
                _tcpIstemciCts = null;
                _receiveTask = null;
                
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
    /// Veriyi aktif TCP bağlantısı üzerinden asenkron olarak gönderir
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
    /// TCP bağlantısını kontrollü biçimde sonlandırır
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
                _tcpIstemciCts?.Cancel();
                _client?.Dispose();

                if (_receiveTask != null)
                {
                    await _receiveTask;
                }
            }
            finally
            {
                _client?.Dispose();
                _tcpIstemciCts?.Dispose();
                
                _client = null;
                _tcpIstemciCts = null;
                _receiveTask = null;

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
    /// TCP bağlantısından gelen byte akışını asenkron olarak okur ve VeriAlındi olayı
    /// aracılığıyla üst katmana iletir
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
        }
        catch (IOException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            if (Durum == HaberlesmeDurumu.Baglandi)
            {
                Durum = HaberlesmeDurumu.Hata;
            }
            
            OturumSonlandi?.Invoke();
        }
    }
}