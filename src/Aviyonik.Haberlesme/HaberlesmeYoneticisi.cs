using Aviyonik.Haberlesme.enums;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Haberlesme;

public sealed class HaberlesmeYoneticisi : IAsyncDisposable
{
    private readonly IHaberlesmeTasiyici _tasiyici;
    private readonly PaketYakalayici _paketYakalayici;
    private readonly object _yakalayiciKilit = new();
    private readonly SemaphoreSlim _lifeCycleLock = new(1, 1);
    private bool _disposed = false;
    
    public event Action<AlinanPaket>? PaketAlindi;
    
    public HaberlesmeYoneticisi(IHaberlesmeTasiyici tasiyici, PaketYakalayici paketYakalayici)
    {
        _tasiyici = tasiyici;
        _paketYakalayici = paketYakalayici;
        
        _tasiyici.VeriAlindi += VeriAlindi;
        _tasiyici.OturumSonlandi += TasiyiciOturumSonlandi;
        _paketYakalayici.PaketAlindi += ParserPaketAlindi;       
    }

    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _lifeCycleLock.WaitAsync(cancellationToken);
        
        try
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            if (_tasiyici.Durum != HaberlesmeDurumu.Durduruldu)
            {
                throw new InvalidOperationException("Haberleşme taşıyıcısı zaten çalışmaktadır.");
            }
            
            lock (_yakalayiciKilit)
            {
                _paketYakalayici.Sifirla();
            }
            
            await _tasiyici.BaslatAsync(cancellationToken);
        }
        finally
        {
            _lifeCycleLock.Release();
        }
    }
    
    public async Task DurdurAsync()
    {
        await _lifeCycleLock.WaitAsync();
        try
        {
            ObjectDisposedException.ThrowIf(_disposed,this);
            try
            {
                await _tasiyici.DurdurAsync();
            }
            finally
            {
                lock (_yakalayiciKilit)
                {
                    _paketYakalayici.Sifirla();
                }
            }
        }
        finally
        {
            _lifeCycleLock.Release();
        }
    }

    private void VeriAlindi(ReadOnlyMemory<byte> veri)
    {
        lock (_yakalayiciKilit)
        {
            switch (_tasiyici.VeriAktarimTuru)
            {
                case VeriAktarimTuru.Akis:
                    _paketYakalayici.Besle(veri.Span);
                    break;
                case VeriAktarimTuru.Datagram:
                    _paketYakalayici.Sifirla();
                    try
                    {
                        _paketYakalayici.Besle(veri.Span);
                    }
                    finally
                    {
                        _paketYakalayici.Sifirla();
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }

    private void ParserPaketAlindi(AlinanPaket paket)
    {
        PaketAlindi?.Invoke(paket);
    }
    
    private void TasiyiciOturumSonlandi()
    {
        lock (_yakalayiciKilit)
        {
           _paketYakalayici.Sifirla();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lifeCycleLock.WaitAsync();
        try
        {
            if (_disposed)
            {
                return;
            }
            
            _disposed = true;
            
            try
            {
                await _tasiyici.DisposeAsync();
            }
            finally
            {
                _tasiyici.VeriAlindi -= VeriAlindi;
                _tasiyici.OturumSonlandi -= TasiyiciOturumSonlandi;
                lock (_yakalayiciKilit)
                {
                    _paketYakalayici.PaketAlindi -= ParserPaketAlindi;
                    _paketYakalayici.Sifirla();
                }
            }
        }
        finally
        {
            _lifeCycleLock.Release();
        }
    }
}