using System.IO;
using System.Text.Json;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Serilestirme;
using KullaniciArayuzu.Loglama;

namespace KullaniciArayuzu.Matlab;

/// <summary>
/// JSONL formatındakş telemetri kayıtlarını okuyarak MATLAB MAT-File v5 formatına dönüştürür.
/// </summary>
public sealed class TelemetriMatlabDonusturucu
{
    public string Donustur(string logDosyasi, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(logDosyasi))
        {
            throw new FileNotFoundException("Log dosyası bulunamadı.", logDosyasi);
        }

        var paket1Verileri = new List<double[]>();
        var paket2Verileri = new List<double[]>();
        
        foreach (var satir in File.ReadLines(logDosyasi))
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            var kayit = JsonSerializer.Deserialize<TelemetriLogKaydi>(satir) ?? throw new InvalidDataException("Boş Log Kaydı");
            
            var payload = Convert.FromHexString(kayit.Veri);

            switch (kayit.PaketKimligi)
            {
                case PaketKimligi.HaberlesmePaket1:
                {
                    var paket = HaberlesmePaket1Serilestiricisi.Deserilestir(payload);
                    paket1Verileri.Add(
                    [
                        paket.Alan1,
                        paket.Alan2,
                        paket.Alan3,
                        paket.Alan4,
                        paket.Alan5,
                        paket.Alan6,
                        paket.Alan7
                    ]);
                    break;
                }

                case PaketKimligi.HaberlesmePaket2:
                {
                    var paket = HaberlesmePaket2Serilestiricisi.Deserilestir(payload);
                    paket2Verileri.Add(
                    [
                        paket.Alan1,
                        paket.Alan2,
                        paket.Alan3,
                        paket.Alan4,
                        paket.Alan5,
                        paket.Alan6
                    ]);
                    break;
                }
            }
        }

        if (paket1Verileri.Count == 0 && paket2Verileri.Count == 0)
        {
            throw new InvalidDataException("Log dosyasında herhangi bir veri bulunamadı.");
        }
        
        cancellationToken.ThrowIfCancellationRequested();

        var raporKlasoru = DosyaYollari.MatlabKlasoru;
        
        Directory.CreateDirectory(raporKlasoru);
        
        var raporDosyasi = Path.Combine(raporKlasoru, $"{Path.GetFileNameWithoutExtension(logDosyasi)}.mat");

        var yazici = new MatFileV5Yazici();
        
        yazici.Yaz(raporDosyasi, paket1Verileri, paket2Verileri);
        
        return raporDosyasi;
    }
}