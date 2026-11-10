using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Aviyonik.KullaniciArayuzu.Viewmodels;
using KullaniciArayuzu;
using KullaniciArayuzu.Otomasyon;

namespace Aviyonik.KullaniciArayuzu;

public partial class MainWindow : Window
{
    private readonly TestYurutucu _testYurutucu;

    private readonly AnaEkranModeli _model;
    private CancellationTokenSource? _testIptalKaynagi;
    private bool _testCalisiyor;
    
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

    private async Task KontrolCalistirAsync(string automationId, CancellationToken cancellationToken)
    {
        await Dispatcher.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            var kontrol = KontrolBul(this, automationId) ?? throw new InvalidOperationException($"Kontrol bulunamadi. {automationId}");

            if (!kontrol.IsEnabled)
            {
                throw new InvalidOperationException($"Kontrol devre disi. {automationId}");
            }

            switch (kontrol)
            {
                case Button buton:
                    KomutCalistir(buton);
                    break;
                case CheckBox checkBox:
                    KomutCalistir(checkBox);
                    break;
                
                default:
                    throw new InvalidOperationException($"Kontrol tipi desteklenmiyor. {automationId}");
            }
        });
    }

    private static void KomutCalistir(ButtonBase kontrol)
    {
        var komut = kontrol.Command;
        var parametre = kontrol.CommandParameter;

        if (komut == null || !komut.CanExecute(parametre))
        {
            throw new InvalidOperationException($"Kontrol komutu calistirilamadi.");
        }
        
        komut.Execute(parametre);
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
        _testIptalKaynagi = new CancellationTokenSource();
        
        TestSonuclariListesi.Items.Clear();
        TestDurumuText.Text = "Test Calisiyor";

        try
        {
            var dosyaYolu = Path.Combine(DosyaYollari.TestKlasoru, "varsayilan-test.json");

            var okuyucu = new TestSenaryoOkyucusu();
            var senaryo = await okuyucu.OkuAsync(dosyaYolu, _testIptalKaynagi.Token);
            _testYurutucu.DevamEt();
            var sonuclar = await _testYurutucu.CalistirAsync(senaryo, _testIptalKaynagi.Token);

            var basarili = sonuclar.Count(s => s.Basarili);
            TestDurumuText.Text = $"Tamamlandi. {basarili} adim basarili, {sonuclar.Count - basarili} adim hata.";
        }
        catch (OperationCanceledException)
        {
            TestDurumuText.Text = "Test iptal edildi.";
        }
        catch (Exception ex)
        {
            TestDurumuText.Text = $"Bir hata olustu: {ex.Message}";
        }
        finally
        {
            _testCalisiyor = false;
            _testIptalKaynagi?.Dispose();
            _testIptalKaynagi = null;
        }
    }

    private void TestDuraklat_Click(object sender, RoutedEventArgs e)
    {
        if (!_testCalisiyor)
        {
            return;
        }
        
        _testYurutucu.Duraklat();
        TestDurumuText.Text = "Test duraklatildi.";
    }

    private void TestDevamEt_Click(object sender, RoutedEventArgs e)
    {
        if (!_testCalisiyor)
        {
            return;
        }
        
        _testYurutucu.DevamEt();
        TestDurumuText.Text = "Test devam ediyor.";
    }
    private void TestDurdur_Click(object sender, RoutedEventArgs e) 
    {
        if (!_testCalisiyor)
        {
            return;
        }
        
        _testIptalKaynagi?.Cancel();
        TestDurumuText.Text = "Test durduruluyor.";
    }
}