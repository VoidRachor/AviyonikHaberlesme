using System.IO;
using MatFileHandler;

namespace KullaniciArayuzu.Matlab;

/// <summary>
/// Telemetri verilerini MATLAB MAT-File v5 formatında dosyaya kaydeder.
/// </summary>
public sealed class MatFileV5Yazici
{
    public void Yaz(string dosyaYolu, IReadOnlyList<double[]> paket1Verileri, IReadOnlyList<double[]> paket2Verileri)
    {
        var builder = new DataBuilder();
        
        var paket1Matrisi = MatrisOlustur(builder, paket1Verileri, 7);
        
        var paket2Matrisi = MatrisOlustur(builder, paket2Verileri, 6);

        var paket1Basliklari = BaslikOlustur(builder, 7);
        
        var paket2Basliklari = BaslikOlustur(builder, 6);

        var degiskenler = new[]
        {
            builder.NewVariable("HaberlesmePaket1Verileri", paket1Matrisi),
            builder.NewVariable("HaberlesmePaket1Basliklari", paket1Basliklari),
            builder.NewVariable("HaberlesmePaket2Verileri", paket2Matrisi),
            builder.NewVariable("HaberlesmePaket2Basliklari", paket2Basliklari)
        };
        
        var matDosyasi = builder.NewFile(degiskenler);
        
        using var stream = new FileStream(dosyaYolu, FileMode.Create, FileAccess.Write);
        
        var yazici = new MatFileWriter(stream);
        yazici.Write(matDosyasi);
    }

    private static IArrayOf<double> MatrisOlustur(DataBuilder builder, IReadOnlyList<double[]> veriler, int sutunSayisi)
    {
        var satirSayisi = veriler.Count;
        var data = new double[satirSayisi * sutunSayisi];

        for (var sutun = 0; sutun < sutunSayisi; sutun++)
        {
            for (var satir = 0; satir < satirSayisi; satir++)
            {
                if (veriler[satir].Length != sutunSayisi)
                {
                    throw new InvalidDataException("Paket alan sayısı hatalı");
                }
                
                data[sutun * satirSayisi + satir] = veriler[satir][sutun];
            }
        }

        return builder.NewArray(data, satirSayisi, sutunSayisi);
    }

    private static ICellArray BaslikOlustur(DataBuilder builder, int alanSayisi)
    {
        var basliklar = builder.NewCellArray(1, alanSayisi);

        for (var i = 0; i < alanSayisi; i++)
        {
            basliklar[0, i] = builder.NewCharArray($"Alan{i + 1}");
        }
        
        return basliklar;
    }
}