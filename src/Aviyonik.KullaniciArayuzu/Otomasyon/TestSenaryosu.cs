using Aviyonik.Protokol.enums;

namespace KullaniciArayuzu.Otomasyon;

public sealed class TestSenaryosu
{
    public string TestAdi { get; set; } = string.Empty;
    
    public List<TestAdimi> Adimlar { get; set; } = [];
}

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

public sealed class BeklenenGeriBesleme
{
    public CevapTipi CevapTipi { get; set; }
    public float CevapDegeri { get; set; }
}