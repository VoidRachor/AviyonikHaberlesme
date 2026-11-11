namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// JSON tabanlı otomasyon test senaryolarının çalıştırılmadan önce doğrulamasını sağlar.
/// </summary>
public sealed class TestSenaryoDogrulayici
{
    public IReadOnlyList<string> Dogrula(TestSenaryosu senaryo)
    {
        var hatalar = new List<string>();

        if (string.IsNullOrWhiteSpace(senaryo.TestAdi))
        {
            hatalar.Add("Test adı boş olamaz.");
        }

        if (senaryo.Adimlar.Count == 0)
        {
            hatalar.Add("Test senaryosunda en az bir adım bulunmalıdır");
            return hatalar;
        }

        var tekrarEdenIdler = senaryo.Adimlar.GroupBy(x => x.Id).Where(x => x.Count() > 1).Select(x => x.Key);

        foreach (var id in tekrarEdenIdler)
        {
            hatalar.Add($"Tekrar eden test adımı ID: {id}");
        }

        foreach (var adim in senaryo.Adimlar)
        {
            if (string.IsNullOrWhiteSpace(adim.Id))
            {
                hatalar.Add($"Test adımı ID boş olamaz");
            }

            if (adim.ZamanAsimiMs <= 0)
            {
                hatalar.Add($"Test adımı {adim.Id} zaman aşımı 0 veya negatif olamaz");
            }

            if (adim.Tip is "KomutGonder" or "AyarGonder")
            {
                if (string.IsNullOrWhiteSpace(adim.AutomationId))
                {
                    hatalar.Add($"Test adımı {adim.Id} automationId boş olamaz");
                }
            }

            if (adim is { Tip: "AyarGonder", GonderilenDeger: not (0.0f or 1.0f) })
            {
                hatalar.Add($"Ayar gonderimi {adim.Id} değeri 0 veya 1 olmalıdır");
            }

            if (adim.Tip is not ("HaberlesmeKontrol" or "KomutGonder" or "AyarGonder"))
            {
                hatalar.Add($"{adim.Id}: Bilinmeyen test adımı tipi: {adim.Tip}");
            }
        }

        return hatalar;
    }
}