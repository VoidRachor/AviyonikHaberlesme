using Aviyonik.Haberlesme.enums;

namespace Aviyonik.Haberlesme.Tasiyicilar;

public interface IHaberlesmeTasiyici : IAsyncDisposable
{
    HaberlesmeDurumu Durum { get; }
    VeriAktarimTuru VeriAktarimTuru { get; }
    bool BagliMi { get; }
    event Action<ReadOnlyMemory<byte>>? VeriAlindi;
    event Action? OturumSonlandi;
    Task BaslatAsync(CancellationToken cancellationToken = default);
    Task GonderAsync(ReadOnlyMemory<byte> veri, CancellationToken cancellationToken = default);
    Task DurdurAsync();
}