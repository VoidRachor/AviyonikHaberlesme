using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

public class TcpIstemciTasiyici : IHaberlesmeTasiyici
{
    private TcpClient? _client;
    private CancellationTokenSource? _lifeTimeCts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _lifeCycleLock = new(1, 1);
    private readonly SemaphoreSlim _veriGonderimLock = new(1, 1);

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
    
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _lifeCycleLock.WaitAsync(cancellationToken);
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
                _lifeTimeCts = new CancellationTokenSource();
                await _client.ConnectAsync(_host, _port, cancellationToken);

                Durum = HaberlesmeDurumu.Baglandi;
                
                _receiveTask = VeriAlmaDongusuAsync(_client, _lifeTimeCts.Token);
            }
            catch (Exception)
            {
                _client?.Dispose();
                _lifeTimeCts?.Dispose();
                
                _client = null;
                _lifeTimeCts = null;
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
        await _veriGonderimLock.WaitAsync(cancellationToken);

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
            _veriGonderimLock.Release();
        }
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
                
                _client = null;
                _lifeTimeCts = null;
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