namespace KullaniciArayuzu.Otomasyon;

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
            hatalar.Add("Test senaryosunda en az bir adim bulunmalidir");
            return hatalar;
        }

        var tekrarEdenIdler = senaryo.Adimlar.GroupBy(x => x.Id).Where(x => x.Count() > 1).Select(x => x.Key);

        foreach (var id in tekrarEdenIdler)
        {
            hatalar.Add($"Tekrar eden test adimi ID: {id}");
        }

        foreach (var adim in senaryo.Adimlar)
        {
            if (string.IsNullOrWhiteSpace(adim.Id))
            {
                hatalar.Add($"Test adimi ID boş olamaz");
            }

            if (adim.ZamanAsimiMs <= 0)
            {
                hatalar.Add($"Test adimi {adim.Id} zaman asimi 0 veya negatif olamaz");
            }

            if (adim.Tip is "KomutGonder" or "AyarGonder")
            {
                if (string.IsNullOrWhiteSpace(adim.AutomationId))
                {
                    hatalar.Add($"Test adimi {adim.Id} automationId boş olamaz");
                }
            }

            if (adim is { Tip: "AyarGonder", GonderilenDeger: not (0.0f or 1.0f) })
            {
                hatalar.Add($"Ayar gonderimi {adim.Id} degeri 0 veya 1 olmalidir");
            }

            if (adim.Tip is not ("HaberlesmeKontrol" or "KomutGonder" or "AyarGonder"))
            {
                hatalar.Add($"{adim.Id}: Bilinmeyen test adimi tipi: {adim.Tip}");
            }
        }

        return hatalar;
    }
}