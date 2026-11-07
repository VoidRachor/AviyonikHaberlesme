using Aviyonik.Protokol.enums;

namespace Aviyonik.Protokol.Paketler;

public sealed record AlinanPaket(PaketKimligi kimlik, byte[] veri);