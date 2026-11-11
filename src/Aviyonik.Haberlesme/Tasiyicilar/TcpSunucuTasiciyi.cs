using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

public class TcpSunucuTasiciyi : IHaberlesmeTasiyici
{
    private TcpListener? _listener;
    private TcpClient? _client;
    private CancellationTokenSource? _lifeTimeCts;
    private Task? _acceptTask;
    private readonly SemaphoreSlim _lifeCycleLock = new(1, 1);
    private readonly SemaphoreSlim _veriGonderimLock = new(1, 1);
    private readonly int _port;
        
    public HaberlesmeDurumu Durum { get; private set; } = HaberlesmeDurumu.Durduruldu;
    public bool BagliMi => Durum == HaberlesmeDurumu.Baglandi;
    public event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    public event Action? OturumSonlandi;
    public VeriAktarimTuru VeriAktarimTuru => VeriAktarimTuru.Akis;
    
    public int DinlenenPort => (_listener?.LocalEndpoint as IPEndPoint)?.Port ?? throw new InvalidOperationException("Sunucu dinlenmiyor.");

    public TcpSunucuTasiciyi(int port)
    {
        _port = port;
    }

    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _lifeCycleLock.WaitAsync(cancellationToken);
        try
        {
            if (Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException($"Sunucu bu durumda başlatılamaz. {Durum}");
            }

            try
            {
                _lifeTimeCts = new CancellationTokenSource();
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();

                Durum = HaberlesmeDurumu.Dinleniyor;
            
                _acceptTask = IstemciKabulDongusuAsync(_lifeTimeCts.Token);
            }
            catch (Exception)
            {
                _listener?.Stop();
                _listener = null;
                _lifeTimeCts?.Dispose();
                _lifeTimeCts = null;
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
                _listener?.Stop();
                _client?.Dispose();

                if (_acceptTask != null)
                    await _acceptTask;
            }
            finally
            {
                _client?.Dispose();
                _listener?.Stop();
                _lifeTimeCts?.Dispose();
                
                _client = null;
                _listener = null;
                _lifeTimeCts = null;
                _acceptTask = null;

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
    
    private async Task IstemciKabulDongusuAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient? client = null;

                try
                {
                    client = await _listener!.AcceptTcpClientAsync(cancellationToken);
                    _client = client;
                    Durum = HaberlesmeDurumu.Baglandi;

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