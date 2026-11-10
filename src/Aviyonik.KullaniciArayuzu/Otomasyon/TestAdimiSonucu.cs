namespace KullaniciArayuzu.Otomasyon;

public sealed record TestAdimiSonucu(string AdimId, string Aciklama, bool Basarili, string Mesaj, DateTimeOffset Baslangic, DateTimeOffset Bitis);