using System.IO;
using System.Text.Json;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Serilestirme;
using KullaniciArayuzu.Loglama;

namespace KullaniciArayuzu.Matlab;

public sealed class TelemetriMatlabDonusturucu
{
    public string Donustur(string LogDosyasi, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(LogDosyasi))
        {
            throw new FileNotFoundException("Log dosyası bulunamadı.", LogDosyasi);
        }

        var paket1verileri = new List<double[]>();
        var paket2verileri = new List<double[]>();
        
        foreach (var satir in File.ReadLines(LogDosyasi))
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            var kayit = JsonSerializer.Deserialize<TelemetriLogKaydi>(satir) ?? throw new InvalidDataException("Bos Log Kaydi");
            
            var payload = Convert.FromHexString(kayit.Veri);

            switch (kayit.PaketKimligi)
            {
                case PaketKimligi.HaberlesmePaket1:
                {
                    var paket = HaberlesmePaket1Serilestiricisi.Deserilestir(payload);
                    paket1verileri.Add(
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
                    paket2verileri.Add(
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

        if (paket1verileri.Count == 0 && paket2verileri.Count == 0)
        {
            throw new InvalidDataException("Log dosyasinda herhangi bir veri bulunamadi.");
        }
        
        cancellationToken.ThrowIfCancellationRequested();

        var raporKlasoru = DosyaYollari.MatlabKlasoru;
        
        Directory.CreateDirectory(raporKlasoru);
        
        var raporDosyasi = Path.Combine(raporKlasoru, $"{Path.GetFileNameWithoutExtension(LogDosyasi)}.mat");

        var yazici = new MatFileV5Yazici();
        
        yazici.Yaz(raporDosyasi, paket1verileri, paket2verileri);
        
        return raporDosyasi;
    }
}