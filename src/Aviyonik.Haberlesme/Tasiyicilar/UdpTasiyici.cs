using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

public class UdpTasiyici : IHaberlesmeTasiyici
{
    private readonly IPEndPoint _yerelEndPoint;
    private readonly IPEndPoint _hedefEndPoint;
    private CancellationTokenSource? _lifeTimeCts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _lifeCycleLock = new(1, 1);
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
    
    
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _lifeCycleLock.WaitAsync(cancellationToken);
        try
        {
            if (Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException("Haberleşme tasiyici zaten calisiyor.");
            }

            try
            {
                _lifeTimeCts = new CancellationTokenSource();
                _client = new UdpClient(_yerelEndPoint);

                if (OperatingSystem.IsWindows())
                {
                    const int sioUdpConnReset = -1744830452;
                    _client.Client.IOControl((IOControlCode)sioUdpConnReset, [0, 0, 0, 0], null);
                }

                Durum = HaberlesmeDurumu.Baglandi;
                
                _receiveTask = VeriAlmaDongusuAsync(_client, _lifeTimeCts.Token);
            }
            catch (Exception)
            {
                _client?.Dispose();
                _lifeTimeCts?.Dispose();
                
                _lifeTimeCts = null;
                _client = null;
                _receiveTask = null;
                Durum = HaberlesmeDurumu.Durduruldu;
                throw;
            }
            
        }
        finally
        {
            _lifeCycleLock.Release();
        }
    }

    public async Task GonderAsync(ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default)
    {
        var client = _client;
        
        if (!BagliMi || client == null)
        {
            throw new InvalidOperationException("Tasiyici bagli degil");
        }

        var gonderilenByte = await client.SendAsync(veri, _hedefEndPoint, cancellationToken);
        
        System.Diagnostics.Debug.WriteLine($"UDP GONDERIM TAMAMLANDI: {gonderilenByte}/{veri.Length} byte");
    }

    public async Task DurdurAsync()
    {
        await _lifeCycleLock.WaitAsync();
        try
        {
            if (Durum == HaberlesmeDurumu.Durduruldu)
            {
                return;
            }

            Durum = HaberlesmeDurumu.Durduruluyor;

            try
            {
                _lifeTimeCts?.Cancel();
                _client?.Dispose();
                if (_receiveTask != null)
                {
                    await _receiveTask;
                }
            }
            finally
            {
                _client?.Dispose();
                _lifeTimeCts?.Dispose();
                _lifeTimeCts = null;
                _client = null;
                _receiveTask = null;
                Durum = HaberlesmeDurumu.Durduruldu;
            }
        }
        finally
        {
            _lifeCycleLock.Release();
        }
    }
    
    public async ValueTask DisposeAsync()
    {
        await DurdurAsync();
    }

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
                    System.Diagnostics.Debug.WriteLine("UDP ICMP Port Ulasilamaz Hatasi alindi dinleme devam ediyor");
                    continue;
                }

                if (!sonuc.RemoteEndPoint.Equals(_hedefEndPoint))
                {
                    continue;
                }
                
                VeriAlindi?.Invoke(sonuc.Buffer);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal kapanis
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanis sirasinda socket kapatildi.
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // Kapanis sirasinda socket hatasi
        }
        catch (SocketException ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"UDP SOCKET HATASI: {ex.SocketErrorCode} - {ex.Message}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"UDP RECEIVE HATASI: {ex}");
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