using System.IO;
using KullaniciArayuzu.enums;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// Otomasyon testlerinin çalıştırma sonuçlarını PDF formatında raporlar.
/// </summary>
public sealed class PdfTestRaporOlusturucu
{
    public Task<string> OlusturAsync(TestCalistirmaSonucu sonuc, string raporKlasoru, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        Directory.CreateDirectory(raporKlasoru);

        var belge = new Document
        {
            Info =
            {
                Title = $"Test Raporu - {sonuc.TestAdi}"
            }
        };
        
        belge.Styles["Normal"]!.Font.Name = "Arial";
        belge.Styles["Normal"]!.Font.Size = 10;
        
        var bolum = belge.AddSection();
        
        var baslik = bolum.AddParagraph("AVIYONIK TEST RAPORU");
        baslik.Format.Font.Size = 18;
        baslik.Format.Font.Bold = true;
        baslik.Format.SpaceAfter = Unit.FromCentimeter(0.8);
        
        BilgiEkle(bolum, "Test Adı", sonuc.TestAdi);
        BilgiEkle(bolum, "Çalıştırma ID", sonuc.CalistirmaId.ToString());
        BilgiEkle(bolum, "Başlangıç", sonuc.Baslangic.ToString("dd.MM.yyyy HH:mm:ss"));
        BilgiEkle(bolum, "Bitiş", sonuc.Bitis?.ToString("dd.MM.yyyy HH:mm:ss") ?? "-");
        BilgiEkle(bolum, "Genel Sonuç", sonuc.Durum.ToString());
        
        var altBaslik = bolum.AddParagraph("TEST ADIMLARI");
        altBaslik.Format.Font.Bold = true;
        altBaslik.Format.SpaceAfter = Unit.FromCentimeter(0.8);
        altBaslik.Format.SpaceBefore = Unit.FromCentimeter(0.3);
        
        var tablo = bolum.AddTable();
        tablo.Borders.Width = 0.5;
        
        tablo.AddColumn(Unit.FromCentimeter(2));
        tablo.AddColumn(Unit.FromCentimeter(7));
        tablo.AddColumn(Unit.FromCentimeter(3));
        tablo.AddColumn(Unit.FromCentimeter(5));
        
        var baslikSatiri = tablo.AddRow();
        baslikSatiri.HeadingFormat = true;
        baslikSatiri.Shading.Color = Colors.LightGray;
        
        baslikSatiri.Cells[0].AddParagraph("Adım");
        baslikSatiri.Cells[1].AddParagraph("Açıklama");
        baslikSatiri.Cells[2].AddParagraph("Sonuç");
        baslikSatiri.Cells[3].AddParagraph("Mesaj");

        var sonucHaritasi = sonuc.AdimSonuclari.ToDictionary(x => x.AdimId);

        foreach (var adim in sonuc.PlanlananAdimlar)
        {
            var satir = tablo.AddRow();
            
            satir.Cells[0].AddParagraph(adim.Id);
            satir.Cells[1].AddParagraph(adim.Aciklama);

            if (sonucHaritasi.TryGetValue(adim.Id, out var adimSonucu))
            {
                satir.Cells[2].AddParagraph(adimSonucu.Basarili ? "Başarılı" : "Başarısız");
                satir.Cells[3].AddParagraph(adimSonucu.Mesaj);
            }
            else
            {
                satir.Cells[2].AddParagraph("Çalıştırılmadı");
                satir.Cells[3].AddParagraph(sonuc.Durum == TestDurumu.IptalEdildi ? "Test iptal edildi" : "Test adımı çalıştırılamadı");
            }
        }

        var toplam = sonuc.PlanlananAdimlar.Count;
        var basarili = sonuc.AdimSonuclari.Count(x => x.Basarili);
        var basarisiz = sonuc.AdimSonuclari.Count(x => !x.Basarili);
        var calistirilmadi = toplam - sonuc.AdimSonuclari.Count;
        
        var ozet = bolum.AddParagraph();
        ozet.Format.SpaceBefore = Unit.FromCentimeter(0.5);
        
        ozet.AddFormattedText("Test Özeti: ", TextFormat.Bold);
        ozet.AddLineBreak();
        
        ozet.AddText($"Toplam: {toplam} adım");
        ozet.AddLineBreak();
        
        ozet.AddText($"Başarılı: {basarili} adım");
        ozet.AddLineBreak();
        
        ozet.AddText($"Başarısız: {basarisiz} adım");
        ozet.AddLineBreak();
        
        ozet.AddText($"Çalıştırılmadı: {calistirilmadi} adım");

        var dosyaadi = $"TestRaporu_{sonuc.Baslangic:yyyyMMdd_HHmmss}_{sonuc.CalistirmaId:N}.pdf";
        var dosyaYolu = Path.Combine(raporKlasoru, dosyaadi);

        var renderer = new PdfDocumentRenderer
        {
            Document = belge
        };
        
        renderer.RenderDocument();
        renderer.PdfDocument.Save(dosyaYolu);

        return Task.FromResult(dosyaYolu);
    }

    private static void BilgiEkle(Section bolum, string baslik, string deger)
    {
        var paragraf = bolum.AddParagraph();
        paragraf.AddFormattedText($"{baslik} : ", TextFormat.Bold);
        paragraf.AddText(deger);
    }
}