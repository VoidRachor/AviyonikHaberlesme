using Aviyonik.Protokol.enums;

namespace Aviyonik.Protokol.Paketler;

public readonly record struct Haberlesme1Paketi(byte Alan1, byte Alan2, byte Alan3, short Alan4, short Alan5, float Alan6, float Alan7);

public readonly record struct Haberlesme2Paketi(byte Alan1, byte Alan2, short Alan3, int Alan4, uint Alan5, double Alan6);

public readonly record struct AyarPaketi(AyarTipi AyarTipi, float Deger);

public readonly record struct KomutPaketi(KomutTipi KomutTipi);

public readonly record struct GeriBeslemePaketi(CevapTipi CevapTipi, float CevapDegeri);