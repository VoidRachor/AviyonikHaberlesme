using System.Collections.ObjectModel;
using System.Net;
using System.Windows;
using Aviyonik.Haberlesme;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KullaniciArayuzu;
using KullaniciArayuzu.Loglama;
using KullaniciArayuzu.Matlab;
using KullaniciArayuzu.Otomasyon;

namespace Aviyonik.KullaniciArayuzu.Viewmodels;

/// <summary>
/// Aviyonik kullanıcı arayüzünün haberleşme, telemetri, komut ve ayar işlemlerini yöneten ana ViewModel sınıfıdır
/// TCP/UDP bağlantı yaşam döngüsünü yönetir ve alınan paketleri kullanıcı arayüzüne yansıtır ve geri beslemelere göre kontrol durumlarını günceller.
/// </summary>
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
    [NotifyCanExecuteChangedFor(nameof(KomutGonderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AyarGonderCommand))]
    [NotifyPropertyChangedFor(nameof(BaglantiAyarlariDegistirilebilir))]
    [NotifyPropertyChangedFor(nameof(UdpYerelPortDegistirilebilir))]
    private bool _bagliMi;
    
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BaglanCommand))]
    [NotifyCanExecuteChangedFor(nameof(BaglantiyiKesCommand))]
    [NotifyCanExecuteChangedFor(nameof(KomutGonderCommand))]
    [NotifyCanExecuteChangedFor(nameof(AyarGonderCommand))]
    [NotifyPropertyChangedFor(nameof(BaglantiAyarlariDegistirilebilir))]
    [NotifyPropertyChangedFor(nameof(UdpYerelPortDegistirilebilir))]
    private bool _baglantiIslemiSuruyor;
    
    [ObservableProperty]
    private int _gecerliPaketSayisi;

    [ObservableProperty]
    private int _gecersizPaketSayisi;
    
    [ObservableProperty]
    private Haberlesme1Paketi? _haberlesme1;

    [ObservableProperty]
    private Haberlesme2Paketi? _haberlesme2;
    
    [ObservableProperty]
    private GeriBeslemePaketi? _geriBeslemePaketi;
    
    [ObservableProperty]
    private bool _inisIsiklariAcik;

    [ObservableProperty]
    private bool _taksiIsiklariAcik;

    [ObservableProperty]
    private bool _navigasyonIsiklariAcik;

    [ObservableProperty]
    private bool _isaretIsiklariAcik;
    
    [ObservableProperty]
    private bool _inisIsiklariBekleme;

    [ObservableProperty]
    private bool _taksiIsiklariBekleme;

    [ObservableProperty]
    private bool _navigasyonIsiklariBekleme;

    [ObservableProperty]
    private bool _isaretIsiklariBekleme;
    
    public ObservableCollection<string> GelenPaketler { get; } = [];
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UdpYerelPortDegistirilebilir))]
    private bool _udpSecili;

    [ObservableProperty]
    private int _udpYerelPort = 5001;

    private readonly TelemetriLogKaydedici _logKaydedici = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KaydiBaslatCommand))]
    [NotifyCanExecuteChangedFor(nameof(KaydiDurdurCommand))]
    private bool _kayitAktif;
    
    [ObservableProperty]
    private string _kayitDurumu = "Kayit Yapilmiyor";
    
    private bool KayitBaslatilabilirMi() => !KayitAktif;
    
    private bool KayitDurdurulabilirMi() => KayitAktif;
    
    private readonly TelemetriLogOynatici _logOynatici = new();
    
    [ObservableProperty]
    private string? _secilenLogDosyasi;
    
    [ObservableProperty]
    private string _oynatmaDurumu = "Durduruldu";
    
    private readonly TestPaketGozlemcisi _testPaketGozlemcisi = new();
    public TestPaketGozlemcisi TestPaketGozlemcisi => _testPaketGozlemcisi;

    [ObservableProperty] 
    [NotifyPropertyChangedFor(nameof(ManuelKontrollerAktif))]
    private bool _otomasyonAktif;
    
    public bool ManuelKontrollerAktif => !OtomasyonAktif;

    public AnaEkranModeli()
    {
        _logOynatici.PaketOynatildi += LogPaketOynatildi;
        _logOynatici.OynatmaTamamlandi += LogOynatmaTamamlandi;
        _logOynatici.OynatmaHatasi += LogOynatmaHatasi;
    }
    
    /// <summary>
    /// Seçilen TCP/UDP taşıyıcısını oluşturur paket yakalayıcıyı haberleşme yöneticisine bağlar ve iletişimi başlatır.
    /// </summary>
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
            IHaberlesmeTasiyici tasiyici = UdpSecili
                ? new UdpTasiyici(new IPEndPoint(IPAddress.Loopback, UdpYerelPort), new IPEndPoint(IPAddress.Parse(IpAdresi), Port))
                : new TcpIstemciTasiyici(IpAdresi, Port);
            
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
            _paketSayilariIsleyicisi = sayiIsleyicisi;

            BagliMi = true;
            BaglantiDurumu = UdpSecili
                ? $"UDP hazır (yerel: {UdpYerelPort}, hedef: {IpAdresi}:{Port})"
                : "TCP bağlandı";
            
            await TumIsikDurumlariniSorgulaAsync(yonetici);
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

    /// <summary>
    /// Aktif haberleşme bağlantısını sonlandırır, event aboneliklerini kaldırır ve bağlantıya ait kaynakları serbest bırakır.
    /// </summary>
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
            BaglantiDurumu = $"Bağlantı kapatılırken hata: {e.Message}";
        }
        finally
        {
            BaglantiIslemiSuruyor = false;
            TumBeklemeDurumlariniTemizle();
        }
    }

    [RelayCommand(CanExecute = nameof(KomutGonderilebilirMi))]
    private async Task KomutGonderAsync(KomutTipi komutTipi)
    {
        var yonetici = _haberlesmeYoneticisi;

        if (yonetici == null || !KomutGonderilebilirMi())
        {
            return;
        }

        var komutPaketi = new KomutPaketi(komutTipi);
        var komutVerisi = KomutPaketSerilestiricisi.Serilestir(komutPaketi);
        await yonetici.GonderAsync(PaketKimligi.KomutPaket, komutVerisi);
    }

    [RelayCommand(CanExecute = nameof(KomutGonderilebilirMi))]
    private async Task AyarGonderAsync(AyarTipi ayarTipi)
    {
        if (!KomutGonderilebilirMi())
        {
            return;
        }
        
        var mevcutDurum = ayarTipi switch
        {
            AyarTipi.Ayar1 => InisIsiklariAcik,
            AyarTipi.Ayar2 => TaksiIsiklariAcik,
            AyarTipi.Ayar3 => NavigasyonIsiklariAcik,
            AyarTipi.Ayar4 => IsaretIsiklariAcik,
            _ => throw new ArgumentOutOfRangeException(nameof(ayarTipi))
        };

        var yeniDeger = mevcutDurum ? 0.0f : 1.0f;

        try
        {
            await AyarDegeriGonderAsync(ayarTipi, yeniDeger);
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine($"Ayar gonderilirken hata: {e.Message}");
        }
    }
    /// <summary>
    /// Belirtilen ayar için 0 veya 1 değerini haberleşme kanalı üzerinden gönderir.
    /// </summary>
    public async Task AyarDegeriGonderAsync(AyarTipi ayarTipi, float deger)
    {
        if (deger is not (0.0f or 1.0f))
        {
            throw new ArgumentOutOfRangeException(nameof(deger));
        }
        
        var yonetici = _haberlesmeYoneticisi;

        if (yonetici == null || !KomutGonderilebilirMi())
        {
            throw new InvalidOperationException("Aktif haberleşme baglantısı yok.");
        }

        var bekliyorMu = ayarTipi switch
        {
            AyarTipi.Ayar1 => InisIsiklariBekleme,
            AyarTipi.Ayar2 => TaksiIsiklariBekleme,
            AyarTipi.Ayar3 => NavigasyonIsiklariBekleme,
            AyarTipi.Ayar4 => IsaretIsiklariBekleme,
            _ => throw new ArgumentOutOfRangeException(nameof(ayarTipi))
        };

        if (bekliyorMu)
        {
            throw new InvalidOperationException("Bu ayar için geri besleme bekleniyor.");
        }
        
        BeklemeDurumunuAyarla(ayarTipi, true);

        try
        {
            var ayarPaketi = new AyarPaketi(ayarTipi, deger);
            var ayarVerisi = AyarPaketSerilestiricisi.Serilestir(ayarPaketi);

            await yonetici.GonderAsync(PaketKimligi.AyarPaket, ayarVerisi);
        }
        catch
        {
            if (ReferenceEquals(_haberlesmeYoneticisi, yonetici))
            {
                BeklemeDurumunuAyarla(ayarTipi, false);
            }

            throw;
        }
    }

    [RelayCommand(CanExecute = nameof(KayitBaslatilabilirMi))]
    private async Task KaydiBaslatAsync()
    {
        try
        {
            await _logKaydedici.BaslatAsync();
            
            KayitAktif = true;
            KayitDurumu = $"Kayıt devam ediyor: {_logKaydedici.DosyaYolu}";
        }
        catch (Exception e)
        {
            KayitDurumu = $"Kayıt başlatılırken hata: {e.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(KayitDurdurulabilirMi))]
    private async Task KaydiDurdurAsync()
    {
        try
        {
            await _logKaydedici.DurdurAsync();

            KayitDurumu = $"Kayıt tamamlandı: {_logKaydedici.DosyaYolu}";
        }
        catch (Exception e)
        {
            KayitDurumu = $"Kayıt durdurulurken hata: {e.Message}";
        }
        finally
        {
            KayitAktif = false;
        }
    }

    private bool BaglanabilirMi()
    {
        return !BagliMi && !BaglantiIslemiSuruyor && _logOynatici.Durum == global::KullaniciArayuzu.enums.OynatmaDurumu.Durduruldu;
    }

    private bool BaglantiKesilebilirMi()
    {
        return BagliMi && !BaglantiIslemiSuruyor;
    }
    
    private bool KomutGonderilebilirMi()
    {
        return BagliMi && !BaglantiIslemiSuruyor;
    }
    
    private void OturumSonlandi(HaberlesmeYoneticisi yonetici)
    {
        _ = Application.Current.Dispatcher.BeginInvoke(new Action(() => _ = BeklenmedikKopmaAsync(yonetici)));
    }
    
    /// <summary>
    /// Beklenmedik bağlantı kopmalarında aktif oturumu temizler ve kullanıcı arayüzünün bağlantı durumunu günceller.
    /// </summary>
    /// <param name="yonetici"></param>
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
        BaglantiDurumu = "Bağlantı sonlandı, temizleniyor...";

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
            BaglantiDurumu = "Sunucu baglantıyı sonlandırdı.";
        }
        catch (Exception e)
        {
            BagliMi = false;
            BaglantiDurumu = $"Bağlantı sonlandı, temizleme hatası: {e.Message}";
        }
        finally
        {
            BaglantiIslemiSuruyor = false;
            TumBeklemeDurumlariniTemizle();
        }
    }

    /// <summary>
    /// Haberleşme katmanından gelen paketleri işler ve ilgili ViewModel özelliklerini günceller.
    /// </summary>
    private void PaketAlindi(HaberlesmeYoneticisi yonetici, AlinanPaket paket)
    {
        // Bağlantı değişmişse önceki oturumdan gelen paket mevcut kullanıcı arayüzüne uygulanmaz.
        if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
        {
            return;            
        }

        if (paket.kimlik is PaketKimligi.HaberlesmePaket1 or PaketKimligi.HaberlesmePaket2)
        {
            if (_logKaydedici.KayitAktif)
            {
                var kayit = new TelemetriLogKaydi(DateTimeOffset.UtcNow, paket.kimlik, Convert.ToHexString(paket.veri));

                if (!_logKaydedici.Kaydet(kayit) && _logKaydedici.KayitAktif)
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(() => KayitDurumu = "UYARI: Telemetri kaydı kuyruğa alınamadı."));
                }
            }
        }
        // Paket alma bildirimi UI thread'i dışında gelebilir. Dispatcher aracılığıyla güncellenir.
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
                        _testPaketGozlemcisi.TelemetriBildir(PaketKimligi.HaberlesmePaket1);
                        break;
                    case PaketKimligi.HaberlesmePaket2:
                        Haberlesme2 = HaberlesmePaket2Serilestiricisi.Deserilestir(paket.veri);
                        _testPaketGozlemcisi.TelemetriBildir(PaketKimligi.HaberlesmePaket2);
                        break;
                    case PaketKimligi.GeriBeslemePaket:
                        var geriBesleme = GeriBeslemePaketSerilestiricisi.Deserilestir(paket.veri);
                        GeriBeslemePaketi = geriBesleme;
                        
                        _testPaketGozlemcisi.GeriBeslemeBildir(geriBesleme);

                        if (geriBesleme.CevapTipi is CevapTipi.Ayar1 or CevapTipi.Ayar2 or CevapTipi.Ayar3 or CevapTipi.Ayar4)
                        {
                            BeklemeDurumunuAyarla((AyarTipi)geriBesleme.CevapTipi, false);
                        }

                        if (geriBesleme.CevapDegeri == 1.0f)
                        {
                            switch (geriBesleme.CevapTipi)
                            {
                                case CevapTipi.Komut1:
                                case CevapTipi.Komut2:
                                    _ = DurumSorgulaAsync(yonetici, KomutTipi.AyarSorgu1);
                                    break;
                                
                                case CevapTipi.Komut3:
                                    _ = TumIsikDurumlariniSorgulaAsync(yonetici);
                                    break;
                            }
                        }

                        if (geriBesleme.CevapDegeri is not(0.0f or 1.0f))
                        {
                            break;
                        }

                        var acikMi = geriBesleme.CevapDegeri == 1.0f;

                        switch (geriBesleme.CevapTipi)
                        {
                            case CevapTipi.Ayar1:
                            case CevapTipi.AyarSorgu1:
                                InisIsiklariAcik = acikMi;
                                break;
                            case CevapTipi.Ayar2:
                            case CevapTipi.AyarSorgu2:
                                TaksiIsiklariAcik = acikMi;
                                break;
                            case CevapTipi.Ayar3:
                            case CevapTipi.AyarSorgu3:
                                NavigasyonIsiklariAcik = acikMi;
                                break;
                            case CevapTipi.Ayar4:
                            case CevapTipi.AyarSorgu4:
                                IsaretIsiklariAcik = acikMi;
                                break;
                        }
                        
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
    
    private async Task DurumSorgulaAsync(HaberlesmeYoneticisi yonetici, KomutTipi komutTipi)
    {
        try
        {
            if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
                return;

            var komut = new KomutPaketi(komutTipi);
            var veri = KomutPaketSerilestiricisi.Serilestir(komut);

            await yonetici.GonderAsync(PaketKimligi.KomutPaket, veri);
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine($"Durum sorgulama hatasi: {e.Message}");
        }
    }
    
    private async Task TumIsikDurumlariniSorgulaAsync(HaberlesmeYoneticisi yonetici)
    {
        foreach (var komutTipi in new[] { KomutTipi.AyarSorgu1, KomutTipi.AyarSorgu2, KomutTipi.AyarSorgu3, KomutTipi.AyarSorgu4 })
        {
            if (!ReferenceEquals(_haberlesmeYoneticisi, yonetici))
                return;

            await DurumSorgulaAsync(yonetici, komutTipi);
        }
    }
    
    public bool BaglantiAyarlariDegistirilebilir => !BagliMi && !BaglantiIslemiSuruyor;

    public bool UdpYerelPortDegistirilebilir => UdpSecili && BaglantiAyarlariDegistirilebilir;
    
    private void BeklemeDurumunuAyarla(AyarTipi ayarTipi, bool pending)
    {
        switch (ayarTipi)
        {
            case AyarTipi.Ayar1:
                InisIsiklariBekleme = pending;
                break;
            case AyarTipi.Ayar2:
                TaksiIsiklariBekleme = pending;
                break;
            case AyarTipi.Ayar3:
                NavigasyonIsiklariBekleme = pending;
                break;
            case AyarTipi.Ayar4:
                IsaretIsiklariBekleme = pending;
                break;
        }
    }
    
    private void TumBeklemeDurumlariniTemizle()
    {
        InisIsiklariBekleme = false;
        TaksiIsiklariBekleme = false;
        NavigasyonIsiklariBekleme = false;
        IsaretIsiklariBekleme = false;
    }
    
    [RelayCommand]
    private void LogDosyasiSec()
    {
        if (_logOynatici.Durum != global::KullaniciArayuzu.enums.OynatmaDurumu.Durduruldu)
        {
            return;
        }
        
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Telemetri Log Dosyası Seç",
            Filter = "JSONL Dosyaları (*.jsonl)|*.jsonl",
            InitialDirectory = DosyaYollari.LogKlasoru
        };

        if (dialog.ShowDialog() == true)
        {
            SecilenLogDosyasi = dialog.FileName;
            OynatmaDurumu = "Dosya seçildi";
        }
    }

    /// <summary>
    /// Seçilen JSONL telemetri kaydının oynatılmasını başlatır. Canlı bağlantı durumunda oynatma başlatılmaz.
    /// </summary>
    [RelayCommand]
    private async Task LogOynatAsync()
    {
        if (string.IsNullOrWhiteSpace(SecilenLogDosyasi))
        {
            return;
        }
        
        // Bağlantı kurulurken de playback başlatılmamalı.
        if (BagliMi || BaglantiIslemiSuruyor)
        {
            OynatmaDurumu = "Önce bağlantıyı kapatın.";
            return;
        }

        try
        {
            await _logOynatici.BaslatAsync(SecilenLogDosyasi);
            
            GelenPaketler.Clear();
            Haberlesme1 = null;
            Haberlesme2 = null;
            
            OynatmaDurumu = "Oynatılıyor";
            BaglanCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            OynatmaDurumu = $"Oynatma hatası: {ex.Message}";
        }
    }

    [RelayCommand]
    private void LogDuraklat()
    {
        _logOynatici.Duraklat();
        OynatmaDurumu = "Duraklatıldı";
    }

    [RelayCommand]
    private void LogDevamEt()
    {
        _logOynatici.DevamEt();
        OynatmaDurumu = "Oynatılıyor";
    }

    [RelayCommand]
    private async Task LogDurdurAsync()
    {
        await _logOynatici.DurdurAsync();
        OynatmaDurumu = "Durduruldu";
        BaglanCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Log dosyasından oynatılan telemetri paketini ayrıştırarak kullanıcı arayüzünde görüntüler.
    /// </summary>
    private void LogPaketOynatildi(TelemetriLogKaydi kayit)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            var veri = Convert.FromHexString(kayit.Veri);

            switch (kayit.PaketKimligi)
            {
                case PaketKimligi.HaberlesmePaket1:
                    Haberlesme1 = HaberlesmePaket1Serilestiricisi.Deserilestir(veri);
                    break;
                case PaketKimligi.HaberlesmePaket2:
                    Haberlesme2 = HaberlesmePaket2Serilestiricisi.Deserilestir(veri);
                    break;
            }
            
            GelenPaketler.Add($"{kayit.Zaman:HH:mm:ss.fff} | LOG | Paket: {kayit.PaketKimligi}");
            
            if (GelenPaketler.Count > 200)
            {
                GelenPaketler.RemoveAt(0);
            }
        });
    }

    private void LogOynatmaTamamlandi()
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            OynatmaDurumu = "Oynatma tamamlandı";
            BaglanCommand.NotifyCanExecuteChanged();
        }));
    }
    
    private void LogOynatmaHatasi(Exception ex)
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            OynatmaDurumu = $"Oynatma hatası: {ex.Message}";
            BaglanCommand.NotifyCanExecuteChanged();
        }));
    }

    /// <summary>
    /// Kullanıcının seçtiği JSONL telemetri dosyasını MATLAB MAT-File v5 formatına dönüştürür.
    /// </summary>
    [RelayCommand]
    private async Task MatlabDonusturucuAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "MATLAB'a dönüştürülcek log dosyasını seç",
            Filter = "JSONL Dosyalari (*.jsonl)|*.jsonl"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var donusturucu = new TelemetriMatlabDonusturucu();
            
            var raporDosyasi = await Task.Run(() => donusturucu.Donustur(dialog.FileName));
            
            MessageBox.Show($"MATLAB raporu başarıyla oluşturuldu: {raporDosyasi}", "MATLAB Raporu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception e)
        {
            MessageBox.Show($"MATLAB raporu oluşturulurken hata: {e.Message}", "MATLAB Raporu Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}