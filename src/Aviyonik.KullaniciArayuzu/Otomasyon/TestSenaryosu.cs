using Aviyonik.Protokol.enums;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// JSON dosyasından okunan otomasyon test senaryosunu temsil eder.
/// </summary>
public sealed class TestSenaryosu
{
    public string TestAdi { get; set; } = string.Empty;
    
    public List<TestAdimi> Adimlar { get; set; } = [];
}

/// <summary>
/// Otomasyon dosyasındaki tek bir test adımının yapılandırılmasını temsil eder.
/// </summary>
public sealed class TestAdimi
{
    public string Id { get; set; } = string.Empty;
    
    public string Tip { get; set; } = string.Empty;
    
    public string Aciklama { get; set; } = string.Empty;
    
    public string? AutomationId { get; set; }
    
    public int[]? BeklenenPaketler { get; set; }
    
    public BeklenenGeriBesleme? BeklenenGeriBesleme { get; set; }
    
    public int ZamanAsimiMs { get; set; }
    
    public float? GonderilenDeger { get; set; }
}

/// <summary>
/// Komut veya ayar gönderimi sonrasında doğrulanması beklenen geri besleme
/// </summary>
public sealed class BeklenenGeriBesleme
{
    public CevapTipi CevapTipi { get; set; }
    public float CevapDegeri { get; set; }
}