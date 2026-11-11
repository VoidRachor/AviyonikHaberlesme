using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Aviyonik.KullaniciArayuzu.Viewmodels;
using Aviyonik.Protokol.enums;
using CommunityToolkit.Mvvm.Input;
using KullaniciArayuzu;
using KullaniciArayuzu.Otomasyon;

namespace Aviyonik.KullaniciArayuzu;

public partial class MainWindow : Window
{
    private readonly TestYurutucu _testYurutucu;
    private TestCalistirmaSonucu? _sonTestSonucu;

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
                                               $"{(sonuc.Basarili ? "Basarili" : "Hata")} | " +
                                               $"{sonuc.Mesaj}");
            });
        };
    }

    private async Task KontrolCalistirAsync(TestAdimi adim, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var kontrol = await Dispatcher.InvokeAsync(() =>
        {
            var bulunan = KontrolBul(this, adim.AutomationId);
            if (bulunan == null)
            {
                throw new InvalidOperationException($"Kontrol bulunamadi: {adim.AutomationId}");
            }

            if (!bulunan.IsEnabled)
            {
                throw new InvalidOperationException($"Kontrol devre disi: {adim.AutomationId}");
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
                    throw new InvalidOperationException($"Gonderilecek deger belirtilmemis");
                }
                
                var ayarTipi = checkBox.CommandParameter is AyarTipi tip ? tip : throw new InvalidOperationException("CheckBox CommandParameter'i AyarTipi olmalidir.");
                var gonderim = await Dispatcher.InvokeAsync(() => _model.AyarDegeriGonderAsync(ayarTipi, hedefDeger));
                await gonderim;
                break;
            }
            default:
                throw new InvalidOperationException($"Test adimi tipi '{adim.Tip}' desteklenmiyor.");
        }
    }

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
            throw new InvalidOperationException("Kontrol komutu calistirilamadi.");
        }
        
        await asyncKomut.ExecuteAsync(parametre);
    }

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

    private async void TestBaslat_Click(object sender, RoutedEventArgs e)
    {
        if (_testCalisiyor)
        {
            return;
        }

        if (!_model.BagliMi || _model.BaglantiIslemiSuruyor)
        {
            MessageBox.Show("Once Simulatore baglanilmalidir.");
            return;
        }

        _testCalisiyor = true;
        _model.OtomasyonAktif = true;
        _sonTestSonucu = null;
        _testIptalKaynagi = new CancellationTokenSource();
        
        TestSonuclariListesi.Items.Clear();
        TestDurumuText.Text = "Test Calisiyor";

        try
        {
            var dosyaYolu = Path.Combine(DosyaYollari.TestKlasoru, "varsayilan-test.json");

            var okuyucu = new TestSenaryoOkyucusu();
            var senaryo = await okuyucu.OkuAsync(dosyaYolu, _testIptalKaynagi.Token);
            
            var testSenaryoDogrulayici = new TestSenaryoDogrulayici();
            var hatalar = testSenaryoDogrulayici.Dogrula(senaryo);

            if (hatalar.Count > 0)
            {
                TestDurumuText.Text = "Test senaryosu gecersiz.";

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
            
            _sonTestSonucu = sonuc;
            
            var basarili = sonuc.AdimSonuclari.Count(x => x.Basarili);
            var basarisiz = sonuc.AdimSonuclari.Count - basarili;
            
            TestDurumuText.Text = $"{sonuc.Durum}. {basarili} adim basarili, {basarisiz} adim basarisiz.";
            
            TestSonuclariListesi.Items.Add("PDF Raporu olusturuluyor...");
            
            var raporYolu = await PdfRaporOlusturAsync(sonuc);

            if (raporYolu != null)
            {
                TestSonuclariListesi.Items.Add($"Test Sonuclari PDF Raporuna kaydedildi: {raporYolu}");
            }
            else
            {
                TestSonuclariListesi.Items.Add("PDF Raporu olusturulurken hata olustu. Test sonuclari korundu.");
            }
        }
        catch (OperationCanceledException) when (_testIptalKaynagi?.IsCancellationRequested == true)
        {
            TestDurumuText.Text = "Test baslatilmadan iptal edildi.";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.ToString());
            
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
        TestDurumuText.Text = "Test duraklatildi.";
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