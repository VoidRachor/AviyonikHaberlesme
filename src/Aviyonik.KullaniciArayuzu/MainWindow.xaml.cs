using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Aviyonik.KullaniciArayuzu.Viewmodels;
using Aviyonik.Protokol.enums;
using CommunityToolkit.Mvvm.Input;
using KullaniciArayuzu.Otomasyon;

namespace KullaniciArayuzu;

/// <summary>
/// Kullanıcı arayüzündeki otomasyon testlerinin başlatılmasını kontrol edilmesini
/// ve sonuçlarının görüntülenmesini sağlar.
/// </summary>
public partial class MainWindow : Window
{
    private readonly TestYurutucu _testYurutucu;

    private readonly AnaEkranModeli _model;
    private CancellationTokenSource? _testIptalKaynagi;
    private bool _testCalisiyor;
    private bool _testYurutuluyor;
    
    public MainWindow()
    {
        InitializeComponent();
        _model = new AnaEkranModeli();
        DataContext = _model;
        _testYurutucu = new TestYurutucu(_model.TestPaketGozlemcisi, KontrolCalistirAsync);

        _testYurutucu.AdimTamamlandi += sonuc =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                TestSonuclariListesi.Items.Add($"{sonuc.AdimId} | " +
                                               $"{(sonuc.Basarili ? "Başarılı" : "Hata")} | " +
                                               $"{sonuc.Mesaj}");
            });
        };
    }

    /// <summary>
    /// Test adımlarını belirtilen WPF kontrolünü AutomationId üzerinden bularak
    /// ilgili komut veya ayar gönderme işlemini gerçekleştirir.
    /// </summary>
    private async Task KontrolCalistirAsync(TestAdimi adim, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Kontrolün bulunması ve durumun doğrulanması
        var kontrol = await Dispatcher.InvokeAsync(() =>
        {
            var bulunan = KontrolBul(this, adim.AutomationId);
            if (bulunan == null)
            {
                throw new InvalidOperationException($"Kontrol bulunamadı: {adim.AutomationId}");
            }

            if (!bulunan.IsEnabled)
            {
                throw new InvalidOperationException($"Kontrol devre dışı: {adim.AutomationId}");
            }
            
            return bulunan;
        });
        
        cancellationToken.ThrowIfCancellationRequested();

        switch (adim.Tip)
        {
            case "KomutGonder" when kontrol is Button button:
                var komutGonderimi = await Dispatcher.InvokeAsync(() => KomutCalistirAsync(button));
                await komutGonderimi;
                break;
            case "AyarGonder" when kontrol is CheckBox checkBox:
            {
                if (adim.GonderilenDeger is not float hedefDeger)
                {
                    throw new InvalidOperationException($"Gönderilecek değer belirtilmemiş");
                }
                
                var ayarTipi = checkBox.CommandParameter is AyarTipi tip ? tip : throw new InvalidOperationException("CheckBox CommandParameter'i AyarTipi olmalıdır.");
                var gonderim = await Dispatcher.InvokeAsync(() => _model.AyarDegeriGonderAsync(ayarTipi, hedefDeger));
                await gonderim;
                break;
            }
            default:
                throw new InvalidOperationException($"Test adımı tipi '{adim.Tip}' desteklenmiyor.");
        }
    }

    /// <summary>
    /// WPF kontrolüne bağşı asenkron MVVM komutunu çalıştırır ve komutun sonucunu bekler.
    /// </summary>
    private static async Task KomutCalistirAsync(ButtonBase kontrol)
    {
        var komut = kontrol.Command;
        var parametre = kontrol.CommandParameter;

        if (komut is not IAsyncRelayCommand asyncKomut)
        {
            throw new InvalidOperationException("Kontrol asenkron komut desteklemiyor");
        }

        if (!asyncKomut.CanExecute(parametre))
        {
            throw new InvalidOperationException("Kontrol komutu çalıştırılamadı.");
        }
        
        await asyncKomut.ExecuteAsync(parametre);
    }

    /// <summary>
    /// WPF Visual Tree üzerinden AutomationId ile kontrol bulur.
    /// </summary>
    private static FrameworkElement? KontrolBul(DependencyObject element, string automationId)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var altElement = VisualTreeHelper.GetChild(element, i);

            if (altElement is FrameworkElement frameworkElement && AutomationProperties.GetAutomationId(frameworkElement) == automationId)
            {
                return frameworkElement;
            }

            var bulunan = KontrolBul(altElement, automationId);

            if (bulunan != null)
            {
                return bulunan;
            }
        }
        
        return null;
    }

    /// <summary>
    /// Varsayılan test senaryosunu okuyup doğrular test adımlarını çalıştırır ve tamamlanan testin PDF raporunu oluşturur.
    /// </summary>
    private async void TestBaslat_Click(object sender, RoutedEventArgs e)
    {
        if (_testCalisiyor)
        {
            return;
        }

        if (!_model.BagliMi || _model.BaglantiIslemiSuruyor)
        {
            MessageBox.Show("Önce Simulatöre bağlanılmalıdır.");
            return;
        }

        _testCalisiyor = true;
        _model.OtomasyonAktif = true;
        _testIptalKaynagi = new CancellationTokenSource();
        
        TestSonuclariListesi.Items.Clear();
        TestDurumuText.Text = "Test Çalışıyor";

        try
        {
            var dosyaYolu = Path.Combine(DosyaYollari.TestKlasoru, "varsayilan-test.json");

            var okuyucu = new TestSenaryoOkyucusu();
            var senaryo = await okuyucu.OkuAsync(dosyaYolu, _testIptalKaynagi.Token);
            
            var testSenaryoDogrulayici = new TestSenaryoDogrulayici();
            // Geçersiz senaryolar çalıştırılamaz
            var hatalar = testSenaryoDogrulayici.Dogrula(senaryo);

            if (hatalar.Count > 0)
            {
                TestDurumuText.Text = "Test senaryosu geçersiz.";

                foreach (var hata in hatalar)
                {
                    TestSonuclariListesi.Items.Add(hata);
                }

                return;
            }
            
            _testYurutucu.DevamEt();
            _testYurutuluyor = true;
            TestCalistirmaSonucu sonuc;

            try
            {
                sonuc = await _testYurutucu.CalistirAsync(senaryo, _testIptalKaynagi.Token);
            }
            finally
            {
                _testYurutuluyor = false;
            }

            var basarili = sonuc.AdimSonuclari.Count(x => x.Basarili);
            var basarisiz = sonuc.AdimSonuclari.Count - basarili;
            
            TestDurumuText.Text = $"{sonuc.Durum}. {basarili} adım başarılı, {basarisiz} adim başarısız.";
            
            TestSonuclariListesi.Items.Add("PDF Raporu oluşturuluyor...");
            
            var raporYolu = await PdfRaporOlusturAsync(sonuc);

            if (raporYolu != null)
            {
                TestSonuclariListesi.Items.Add($"Test Sonuçları PDF Raporuna kaydedildi: {raporYolu}");
            }
            else
            {
                TestSonuclariListesi.Items.Add("PDF Raporu oluşturulurken hata oluştu. Test sonuçları korundu.");
            }
        }
        catch (OperationCanceledException) when (_testIptalKaynagi?.IsCancellationRequested == true)
        {
            TestDurumuText.Text = "Test başlatılmadan iptal edildi.";
        }
        catch (Exception ex)
        {
            TestDurumuText.Text = $"Bir hata olustu: {ex.Message}";
        }
        finally
        {
            _testYurutuluyor = false;
            _model.OtomasyonAktif = false;
            _testCalisiyor = false;
            _testIptalKaynagi?.Dispose();
            _testIptalKaynagi = null;
        }
    }

    private void TestDuraklat_Click(object sender, RoutedEventArgs e)
    {
        if (!_testYurutuluyor)
        {
            return;
        }
        
        _testYurutucu.Duraklat();
        TestDurumuText.Text = "Test duraklatıldı.";
    }

    private void TestDevamEt_Click(object sender, RoutedEventArgs e)
    {
        if (!_testYurutuluyor)
        {
            return;
        }
        
        _testYurutucu.DevamEt();
        TestDurumuText.Text = "Test devam ediyor.";
    }
    private void TestDurdur_Click(object sender, RoutedEventArgs e) 
    {
        if (!_testYurutuluyor)
        {
            return;
        }
        
        _testIptalKaynagi?.Cancel();
        TestDurumuText.Text = "Test durduruluyor.";
    }

    /// <summary>
    /// Test sonuçlarından PDF raporunu oluşturur.
    /// </summary>
    /// <param name="sonuc"></param>
    /// <returns></returns>
    private async Task<string?> PdfRaporOlusturAsync(TestCalistirmaSonucu sonuc)
    {
        try
        {
            var raporKlasoru = Path.Combine(DosyaYollari.TestKlasoru, "Raporlar");
            var raporOlusturucu = new PdfTestRaporOlusturucu();
            
            var raporDosyaYolu = await Task.Run(() => raporOlusturucu.OlusturAsync(sonuc, raporKlasoru, CancellationToken.None));
            
            return raporDosyaYolu;
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.Write($"PDF Raporu olusturulurken hata: {e.Message}");
            return null;
        }
    }
}