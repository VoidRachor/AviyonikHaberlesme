using Aviyonik.Protokol.enums;

namespace KullaniciArayuzu.Loglama;

public sealed record TelemetriLogKaydi(DateTimeOffset Zaman, PaketKimligi PaketKimligi, string Veri);