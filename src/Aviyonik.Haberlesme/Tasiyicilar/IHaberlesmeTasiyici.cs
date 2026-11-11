using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;


/// <summary>
/// TCP ve UDP haberleşme taşıyıcılarının ortak arayüzüdür.
/// Yalnızca ham byte verisinin iletilmesi ve alınmasından sorumludur.
/// </summary>
public interface IHaberlesmeTasiyici : IAsyncDisposable
{
    /// <summary>
    /// Taşıyıcının mevcut yaşam döngüsü durumu.
    /// </summary>
    HaberlesmeDurumu Durum { get; }
    /// <summary>
    /// Paket ayrıştırıcının veri sınırlarını doğru yönetebilmesi için gereklidir.
    /// </summary>
    VeriAktarimTuru VeriAktarimTuru { get; }
    /// <summary>
    /// Taşıyıcının veri alışverişine hazır olup olmadığını belirtir.
    /// UDP için bağlantı kurulduğu anlamına gelir.
    /// </summary>
    bool BagliMi { get; }
    /// <summary>
    /// Taşıyıcı üzerinden veri alındığında tetiklenen olaydır.
    /// </summary>
    event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    /// <summary>
    /// Aktif haberleşme ortamı sonlandığında tetiklenen olaydır.
    /// </summary>
    event Action? OturumSonlandi;
    /// <summary>
    /// Taşıyıcıyı başlatır ve veri alımını hazır hale getirir.
    /// </summary>
    /// <param name="cancellationToken">
    /// Başlatma işlemi için kullanılacak iptal belirteci.
    /// </param>
    Task BaslatAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// Verilen byte dizisini taşıyıcı üzerinden gönderir.
    /// </summary>
    /// <param name="veri">Byte verisi</param>
    /// <param name="cancellationToken">
    /// Gönderme işlemi için kullanılacak iptal belirteci.
    /// </param>
    Task GonderAsync(ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default);
    /// <summary>
    /// Taşıyıcıyı durdurur ve veri alımını sonlandırır.
    /// Haberleşme kaynaklarını serbest bırakır.
    /// </summary>
    /// <returns></returns>
    Task DurdurAsync();
}