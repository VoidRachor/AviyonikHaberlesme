using System.Collections.ObjectModel;
using System.Windows;
using Aviyonik.Haberlesme;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviyonik.KullaniciArayuzu.Viewmodels;

public partial class AnaEkranModeli : ObservableObject
{
    private HaberlesmeYoneticisi? _haberlesmeYoneticisi;
    private Action? _oturumSonlandiIsleyicisi;
    private Action<AlinanPaket>? _paketAlindiIsleyicisi;
    private Action<HaberlesmeYoneticisi.PaketSayilari>? _paketSayilariIsleyicisi;
    
    [ObservableProperty]
    private string _ipAdresi = "127.0.0.1";

    [ObservableProperty]
    private int _port = 5000;

    [ObservableProperty]
    private string _baglantiDurumu = "Bağlı değil";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BaglanCommand))]
    [NotifyCanExecuteChangedFor(nameof(BaglantiyiKesCommand))]
    private bool _bagliMi;
    
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BaglanCommand))]
    [NotifyCanExecuteChangedFor(nameof(BaglantiyiKesCommand))]
    private bool _baglantiIslemiSuruyor;
    
    [ObservableProperty]
    private int _gecerliPaketSayisi;

    [ObservableProperty]
    private int _gecersizPaketSayisi;
    
    [ObservableProperty]
    private Haberlesme1Paketi? _haberlesme1;

    [ObservableProperty]
    private Haberlesme2Paketi? _haberlesme2;

    public ObservableCollection<string> GelenPaketler { get; } = [];

    [RelayCommand(CanExecute = nameof(BaglanabilirMi))]
    private async Task BaglanAsync()
    {
        if (!BaglanabilirMi())
        {
            return;
        }
        
        BaglantiIslemiSuruyor = true;
        BaglantiDurumu = "Bağlanıyor...";

        HaberlesmeYoneticisi? yonetici = null;
        Action? isleyici = null;
        Action<AlinanPaket>? paketIsleyicisi = null;
        Action<HaberlesmeYoneticisi.PaketSayilari>? sayiIsleyicisi = null;

        try
        {
            var tasiyici = new TcpIstemciTasiyici(IpAdresi, Port);
            var yakalayici = new PaketYakalayici();

            yonetici = new HaberlesmeYoneticisi(tasiyici, yakalayici);
            var aktifYonetici = yonetici;

            isleyici = () => OturumSonlandi(aktifYonetici);
            yonetici.OturumSonlandi += isleyici;
            paketIsleyicisi = paket => PaketAlindi(aktifYonetici, paket);
            yonetici.PaketAlindi += paketIsleyicisi;
            sayiIsleyicisi = sayilar => PaketSayilariDegisti(aktifYonetici, sayilar);
            yonetici.PaketSayilariDegisti += sayiIsleyicisi;

            await yonetici.BaslatAsync();

            _haberlesmeYoneticisi = yonetici;
            _oturumSonlandiIsleyicisi = isleyici;
            _paketAlindiIsleyicisi = paketIsleyicisi;

            BagliMi = true;
            BaglantiDurumu = "Bağlandı";
        }
        catch (Exception e)
        {
            if (yonetici != null)
            {
                if (isleyici != null)
                {
                    yonetici.OturumSonlandi -= isleyici;
                }

                if (paketIsleyicisi != null)
                {
                    yonetici.PaketAlindi -= paketIsleyicisi;
                }

                if (sayiIsleyicisi != null)
                {
                    yonetici.PaketSayilariDegisti -= sayiIsleyicisi;
                }

                try
                {
                    await yonetici.DisposeAsync();
                }
                catch (Exception temizlikHatasi)
                {
                    System.Diagnostics.Debug.WriteLine($"Baglanti temizleme hatasi: {temizlikHatasi.Message}");
                }
            }
            
            BagliMi = false;
            BaglantiDurumu = $"Bağlantı kurulamadı: {e.Message}";
        }
        finally
        {
            BaglantiIslemiSuruyor = false;
        }
    }

    [RelayCommand(CanExecute = nameof(BaglantiKesilebilirMi))]
    private async Task BaglantiyiKesAsync()
    {
        if (!BaglantiKesilebilirMi())
        {
            return;
        }

        BaglantiIslemiSuruyor = true;
        BaglantiDurumu = "Bağlantı kesiliyor...";
        
        var yonetici = _haberlesmeYoneticisi;
        try
        {
            if (yonetici != null)
            {
                if (_oturumSonlandiIsleyicisi != null)
                {
                    yonetici.OturumSonlandi -= _oturumSonlandiIsleyicisi;
                }

                if (_paketAlindiIsleyicisi != null)
                {
                    yonetici.PaketAlindi -= _paketAlindiIsleyicisi;
                }

                if (_paketSayilariIsleyicisi != null)
                {
                    yonetici.PaketSayilariDegisti -= _paketSayilariIsleyicisi;
                }

                _haberlesmeYoneticisi = null;
                _oturumSonlandiIsleyicisi = null;
                _paketAlindiIsleyicisi = null;
                _paketSayilariIsleyicisi = null;
                await yonetici.DisposeAsync();
            }

            BagliMi = false;
            BaglantiDurumu = "Bağlı değil";
        }
        catch (Exception e)
        {
            BagliMi = false;
            BaglantiDurumu = $"Baglanti kapatilirken hata: {e.Message}";
        }
        finally
        {
            BaglantiIslemiSuruyor = false;
        }
    }
    
    private bool BaglanabilirMi()
    {
        return !BagliMi && !BaglantiIslemiSuruyor;
    }

    private bool BaglantiKesilebilirMi()
    {
        return BagliMi && !BaglantiIslemiSuruyor;
    }
    
    private void OturumSonlandi(HaberlesmeYoneticisi yonetici)
    {
        _ = Application.Current.Dispatcher.BeginInvoke(new Action(() => _ = BeklenmedikKopmaAsync(yonetici)));
    }
    
    private async Task BeklenmedikKopmaAsync(HaberlesmeYoneticisi yonetici)
    {
        if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
        {
            return;
        }

        if (BaglantiIslemiSuruyor)
        {
            return;
        }
        
        BaglantiIslemiSuruyor = true;
        BaglantiDurumu = "Baglanti sonlandi, temizleniyor...";

        try
        {
            if (_oturumSonlandiIsleyicisi != null)
            {
                yonetici.OturumSonlandi -= _oturumSonlandiIsleyicisi;
            }

            if (_paketAlindiIsleyicisi != null)
            {
                yonetici.PaketAlindi -= _paketAlindiIsleyicisi;
            }

            if (_paketSayilariIsleyicisi != null)
            {
                yonetici.PaketSayilariDegisti -= _paketSayilariIsleyicisi;
            }

            _haberlesmeYoneticisi = null;
            _oturumSonlandiIsleyicisi = null;
            _paketAlindiIsleyicisi = null;
            _paketSayilariIsleyicisi = null;
            await yonetici.DisposeAsync();

            BagliMi = false;
            BaglantiDurumu = "Sunucu baglantiyi sonlandirdi.";
        }
        catch (Exception e)
        {
            BagliMi = false;
            BaglantiDurumu = $"Baglanti sonlandi, temizleme hatasi: {e.Message}";
        }
        finally
        {
            BaglantiIslemiSuruyor = false;
        }
    }

    private void PaketAlindi(HaberlesmeYoneticisi yonetici, AlinanPaket paket)
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
            {
                return;
            }

            GelenPaketler.Add(
                $"{DateTime.Now:HH:mm:ss.fff} | " +
                $"Paket: {paket.kimlik} | " +
                $"Veri: {paket.veri.Length} byte");

            if (GelenPaketler.Count > 200)
            {
                GelenPaketler.RemoveAt(0);
            }

            try
            {
                switch (paket.kimlik)
                {
                    case PaketKimligi.HaberlesmePaket1:
                        Haberlesme1 = HaberlesmePaket1Serilestiricisi.Deserilestir(paket.veri);
                        break;
                    case PaketKimligi.HaberlesmePaket2:
                        Haberlesme2 = HaberlesmePaket2Serilestiricisi.Deserilestir(paket.veri);
                        break;
                }
            }
            catch (Exception e)
            {
                System.Diagnostics.Debug.WriteLine($"Telemetri ayristirma hatasi: {e.Message}");
            }
        }));
    }

    private void PaketSayilariDegisti(HaberlesmeYoneticisi yonetici, HaberlesmeYoneticisi.PaketSayilari sayilar)
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
            {
                return;
            }

            GecerliPaketSayisi = sayilar.Gecerli;
            GecersizPaketSayisi = sayilar.Gecersiz;
        }));
    }
}