using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

/// <summary>
/// UDP üzerinden datagram gönderimini ve alımını yönetir.
/// </summary>
public class UdpTasiyici : IHaberlesmeTasiyici
{
    // Gelen datagramların kabul edileceği yerel adres ve port
    private readonly IPEndPoint _yerelEndPoint;
    // Veri gönderilecek ve gelen datagramlarda doğrulanacak hedef adres ve port
    private readonly IPEndPoint _hedefEndPoint;
    // Veri alma döngülerinin çalışma ömrünü yönetir.
    private CancellationTokenSource? _udpTasiyiciCts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _yasamDongusuKilidi = new(1, 1);
    private UdpClient? _client;
    
    public HaberlesmeDurumu Durum { get; private set; } = HaberlesmeDurumu.Durduruldu;
    public bool BagliMi => Durum == HaberlesmeDurumu.Baglandi; // yerel socket hazir
    public event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    public event Action? OturumSonlandi;
    public VeriAktarimTuru VeriAktarimTuru => VeriAktarimTuru.Datagram;
    
    public UdpTasiyici(IPEndPoint yerelEndPoint, IPEndPoint hedefEndPoint)
    {
        _yerelEndPoint = yerelEndPoint;
        _hedefEndPoint = hedefEndPoint;
    }
    
    /// <summary>
    /// Yerel UDP soketini belirtilen endpoint'e bağlar ve asenkron datagram alma döngüsünü başlatır.
    /// </summary>
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _yasamDongusuKilidi.WaitAsync(cancellationToken);
        try
        {
            if (Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException("Haberleşme taşıyıcı zaten çalışıyor.");
            }

            try
            {
                _udpTasiyiciCts = new CancellationTokenSource();
                _client = new UdpClient(_yerelEndPoint);

                if (OperatingSystem.IsWindows())
                {
                    // Windows için UDP gönderiminin ardından ICMP Port Uncreachable hatasını engeller.
                    // SIO_UDP_CONNRESET kapatılarak uzak portun geçici olarak erişilmemesi yüzünden döngünün kesilmesini önler.
                    const int sioUdpConnReset = -1744830452;
                    _client.Client.IOControl((IOControlCode)sioUdpConnReset, [0, 0, 0, 0], null);
                }

                Durum = HaberlesmeDurumu.Baglandi;
                
                _receiveTask = VeriAlmaDongusuAsync(_client, _udpTasiyiciCts.Token);
            }
            catch (Exception)
            {
                _client?.Dispose();
                _udpTasiyiciCts?.Dispose();
                
                _udpTasiyiciCts = null;
                _client = null;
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
    /// Veriyi yapılandırılmış uzak endpoint'e UDP datagramı olarak gönderir.
    /// </summary>
    public async Task GonderAsync(ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default)
    {
        var client = _client;
        
        if (!BagliMi || client == null)
        {
            throw new InvalidOperationException("Taşıyıcı bağlı değil");
        }

        await client.SendAsync(veri, _hedefEndPoint, cancellationToken);
    }
    
    /// <summary>
    /// UDP taşıyıcısını kontrollü biçimde durdurur ve döngünün tamamlanmasını bekledikten sonra kaynakları temizler.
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
                _udpTasiyiciCts?.Cancel();
                _client?.Dispose();
                if (_receiveTask != null)
                {
                    await _receiveTask;
                }
            }
            finally
            {
                _client?.Dispose();
                _udpTasiyiciCts?.Dispose();
                _udpTasiyiciCts = null;
                _client = null;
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
    /// Yerel UDP soketine gelen datagramları asenkron olarak alır ve VeriAlindi olayını tetikler.
    /// </summary>
    private async Task VeriAlmaDongusuAsync(UdpClient client, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                UdpReceiveResult sonuc;

                try
                {
                    sonuc = await client.ReceiveAsync(cancellationToken);
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset && !cancellationToken.IsCancellationRequested)
                {
                    continue;
                }

                if (!sonuc.RemoteEndPoint.Equals(_hedefEndPoint))
                {
                    // Beklenen IP ve port dışındaki datagramlar atlanır.
                    continue;
                }
                
                VeriAlindi?.Invoke(sonuc.Buffer);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal kapanış
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanış sırasında socket kapatıldı.
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanış sırasında socket hatası
        }
        catch (SocketException ex)
        {
            System.Diagnostics.Debug.WriteLine($"UDP soket hatasi: {ex.SocketErrorCode} - {ex.Message}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"UDP Veri Alim Hatasi: {ex}");
        }
        finally
        {
            if (Durum == HaberlesmeDurumu.Baglandi)
            {
                Durum = HaberlesmeDurumu.Hata;
                OturumSonlandi?.Invoke();
            }
        }
    }
}