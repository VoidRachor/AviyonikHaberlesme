using Aviyonik.Haberlesme.enums;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;

namespace Aviyonik.Haberlesme;

/// <summary>
/// Haberleşme taşıyıcısı ile protokol ayrıştırıcısı arasındaki koordinasyonu sağlar.
/// </summary>
public sealed class HaberlesmeYoneticisi : IAsyncDisposable
{
    private readonly IHaberlesmeTasiyici _tasiyici;
    private readonly PaketYakalayici _paketYakalayici;
    // PaketYakalayicinin durumunu eşzamanlı erişimlere karşı korumak için kullanılır.
    private readonly object _yakalayiciKilit = new();
    // Başlatma durdurma ve dispose işlemlerini sıralamak için kullanılır.
    private readonly SemaphoreSlim _yasamDongusuKilidi = new(1, 1);
    private bool _disposed;
    
    /// <summary>
    /// Protokol doğrulamasından geçen bir paket alındığında tetiklenir.
    /// </summary>
    public event Action<AlinanPaket>? PaketAlindi;
    public event Action? OturumSonlandi;
    /// <summary>
    /// Protokol ayrıştırıcısının toplam geçerli ve geçersiz paket sayısını temsil eder.
    /// </summary>
    /// <param name="Gecerli">Geçerli paket sayısı</param>
    /// <param name="Gecersiz">Geçersiz paket sayısı</param>
    public readonly record struct PaketSayilari(int Gecerli, int Gecersiz);

    /// <summary>
    /// Geçerli veya geçersiz paket sayısı değiştiğinde tetiklenir.
    /// </summary>
    public event Action<PaketSayilari>? PaketSayilariDegisti;
    public bool BagliMi => _tasiyici.BagliMi;
    
    public HaberlesmeYoneticisi(IHaberlesmeTasiyici tasiyici, PaketYakalayici paketYakalayici)
    {
        _tasiyici = tasiyici;
        _paketYakalayici = paketYakalayici;
        
        _tasiyici.VeriAlindi += VeriAlindi;
        _tasiyici.OturumSonlandi += TasiyiciOturumSonlandi;
        _paketYakalayici.PaketAlindi += ParserPaketAlindi;       
    }

    /// <summary>
    /// Haberleşme taşıyıcısını başlatır.
    /// </summary>
    public async Task BaslatAsync(CancellationToken cancellationToken = default)
    {
        await _yasamDongusuKilidi.WaitAsync(cancellationToken);
        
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
            _yasamDongusuKilidi.Release();
        }
    }
    
    /// <summary>
    /// Haberleşme taşıyıcısını durdurur.
    /// </summary>
    public async Task DurdurAsync()
    {
        await _yasamDongusuKilidi.WaitAsync();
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
            _yasamDongusuKilidi.Release();
        }
    }

    /// <summary>
    /// Taşıyıcıdan gelen veriyi TCP veya UDP semantiğine uygun şekilde paket ayrıştırıcına aktarır.
    /// </summary>
    private void VeriAlindi(ReadOnlyMemory<byte> veri)
    {
        PaketSayilari? yeniPaketSayilari = null;
        
        lock (_yakalayiciKilit)
        {
            var oncekiGecerli = _paketYakalayici.GecerliPaketSayisi;
            var oncekiGecersiz = _paketYakalayici.GecersizPaketSayisi;
            
            switch (_tasiyici.VeriAktarimTuru)
            {
                case VeriAktarimTuru.Akis:
                    // TCP byte stream olduğu için tek okuma tam paket garantisi yoktur.
                    // Okumalar arasında korunarak eksik paketler sonraki okumalarla tamamlanabilir.
                    _paketYakalayici.Besle(veri.Span);
                    break;
                case VeriAktarimTuru.Datagram:
                    // Önceki datagramdan kalan eksik paket verileri yeni datagramla birleştirilmez.
                    _paketYakalayici.Sifirla();
                    try
                    {
                        _paketYakalayici.Besle(veri.Span);
                    }
                    finally
                    {
                        //Datagram sonunda eksik kalan paket verileri sonlandırılır.
                        _paketYakalayici.DatagramiSonlandir();
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            
            var yeniGecerli = _paketYakalayici.GecerliPaketSayisi;
            var yeniGecersiz = _paketYakalayici.GecersizPaketSayisi;
            
            if (oncekiGecerli != yeniGecerli || oncekiGecersiz != yeniGecersiz)
            {
                yeniPaketSayilari = new PaketSayilari(yeniGecerli, yeniGecersiz);
            }
        }

        if (yeniPaketSayilari != null)
        {
            PaketSayilariDegisti?.Invoke(yeniPaketSayilari.Value);
        }
    }

    private void ParserPaketAlindi(AlinanPaket paket)
    {
        PaketAlindi?.Invoke(paket);
    }
    
    /// <summary>
    /// Taşıyıcı oturumu sona erdiğinde parser durumunu temizler ve oturum sonlanmasını üst katmana bildirir.
    /// </summary>
    private void TasiyiciOturumSonlandi()
    {
        lock (_yakalayiciKilit)
        {
           _paketYakalayici.Sifirla();
        }
        
        OturumSonlandi?.Invoke();
    }

    /// <summary>
    /// Haberleşme taşıyıcısını asenkron olarak kapatır.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _yasamDongusuKilidi.WaitAsync();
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
            _yasamDongusuKilidi.Release();
        }
    }

    /// <summary>
    /// Paket Kimliği ve payload verisini protokol formatına göre serileştirerek aktif haberleşme taşıyıcısı üzerinden gönderir.
    /// </summary>
    public async Task GonderAsync(PaketKimligi kimlik, ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed,this);

        var paket = PaketSerilestiricisi.Serilestir(kimlik, veri.Span);
        
        await _tasiyici.GonderAsync(paket, cancellationToken);
    }
}