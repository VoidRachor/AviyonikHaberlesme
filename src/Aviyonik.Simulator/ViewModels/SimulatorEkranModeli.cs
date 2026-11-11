using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Aviyonik.Haberlesme;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviyonik.Simulator.ViewModels;

/// <summary>
/// Aviyonik Ünite simülatörünün haberleşme ve telemetri işlemlerini yöneten ViewModel sınıfı.
/// </summary>
public partial class SimulatorEkranModeli : ObservableObject
{
    private HaberlesmeYoneticisi? _haberlesmeYoneticisi;
    private CancellationTokenSource? _telemetriCts;
    private Task? _telemetriTask;
    private Action<AlinanPaket>? _paketAlindiIsleyicisi;
    private Channel<AlinanPaket>? _paketKanali;
    private Task? _paketIslemeTask;
    private readonly Stopwatch _sistemSaati = Stopwatch.StartNew();

    private readonly Dictionary<AyarTipi, float> _ayarlar = new()
    {
        [AyarTipi.Ayar1] = 0,
        [AyarTipi.Ayar2] = 0,
        [AyarTipi.Ayar3] = 0,
        [AyarTipi.Ayar4] = 0
    };
    
    [ObservableProperty] 
    private int _port = 5000;

    [ObservableProperty] 
    private string _sunucuDurumu = "Durduruldu";
    
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BaslatCommand))]
    [NotifyCanExecuteChangedFor(nameof(DurdurCommand))]
    [NotifyPropertyChangedFor(nameof(BaglantiAyarlariDegistirilebilir))]
    [NotifyPropertyChangedFor(nameof(UdpHedefPortDegistirilebilir))]
    private bool _sunucuCalisiyor;
    
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BaslatCommand))]
    [NotifyCanExecuteChangedFor(nameof(DurdurCommand))]
    [NotifyPropertyChangedFor(nameof(BaglantiAyarlariDegistirilebilir))]
    [NotifyPropertyChangedFor(nameof(UdpHedefPortDegistirilebilir))]
    private bool _islemSuruyor;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UdpHedefPortDegistirilebilir))]
    private bool _udpSecili;

    [ObservableProperty]
    private int _hedefPort = 5001;
    
    /// <summary>
    /// Seçilen TCP veya UDP protokolüne göre sunucu başlatılır.
    /// </summary>
    [RelayCommand(CanExecute = nameof(BaslatilabilirMi))]
    private async Task BaslatAsync()
    {
        if (!BaslatilabilirMi())
        {
            return;
        }
        IslemSuruyor = true;
        SunucuDurumu = "Başlatılıyor...";
        HaberlesmeYoneticisi? yonetici = null;

        try
        {
            IHaberlesmeTasiyici tasiyici = UdpSecili 
                ? new UdpTasiyici(new IPEndPoint(IPAddress.Loopback, Port), new IPEndPoint(IPAddress.Loopback, HedefPort))
                : new TcpSunucuTasiciyi(Port);
            
            var yakalayici = new PaketYakalayici();
            yonetici = new HaberlesmeYoneticisi(tasiyici, yakalayici);
            
            _telemetriCts = new CancellationTokenSource();
            // Gelen komut ve ayar paketleri haberleşme katmanını bloke etmeden tek tüketicili bir işleme kuyruğuna aktarılır.
            _paketKanali = Channel.CreateUnbounded<AlinanPaket>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = true
            });
            
            var kanal = _paketKanali;

            _paketAlindiIsleyicisi = paket =>
            {
                if (paket.kimlik is PaketKimligi.KomutPaket or PaketKimligi.AyarPaket)
                {
                    kanal.Writer.TryWrite(paket);
                }
            };
            
            yonetici.PaketAlindi += _paketAlindiIsleyicisi;

            _paketIslemeTask = PaketIslemeDongusuAsync(yonetici, _paketKanali.Reader, _telemetriCts.Token);
            
            await yonetici.BaslatAsync();

            _haberlesmeYoneticisi = yonetici;
            _telemetriTask = TelemetriDongusuAsync(yonetici, _telemetriCts.Token);
            SunucuCalisiyor = true;
            SunucuDurumu = UdpSecili
                ? $"UDP hazır (yerel: {Port}, hedef {HedefPort})"
                : $"TCP sunucusu {Port} portunda dinliyor.";
        }
        catch (Exception e)
        {
            var hataMesaji = e.Message;

            try
            {
                await KaynaklariTemizleAsync(yonetici);
            }
            catch (Exception temizlikHatasi)
            {
                System.Diagnostics.Debug.WriteLine($"Baslatma temizleme hatasi: {temizlikHatasi.Message}");
            }
            
            SunucuCalisiyor = false;
            SunucuDurumu = $"Başlatma hatası: {hataMesaji}";
        }
        finally
        {
            IslemSuruyor = false;
        }
    }
    
    [RelayCommand(CanExecute = nameof(DurdurulabilirMi))]
    private async Task DurdurAsync()
    {
        if (!DurdurulabilirMi())
        {
            return;
        }
        
        IslemSuruyor = true;
        SunucuDurumu = "Durduruluyor...";

        try
        {
            await KaynaklariTemizleAsync(_haberlesmeYoneticisi);
            SunucuDurumu = "Durduruldu";
        }
        catch (Exception ex)
        {
            SunucuDurumu = $"Telemetri durdurma hatası: {ex.Message}";
        }
        finally
        {
            SunucuCalisiyor = false;
            IslemSuruyor = false;
        }
    }

    /// <summary>
    /// Simülatör çalışırken 200ms aralıklarla iki telemetri paketini oluşturarak aktif haberleşme kanalı üzerinden gönderir.
    /// </summary>
    private async Task TelemetriDongusuAsync(HaberlesmeYoneticisi yonetici, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                //Simülatör başlangıcından itibaren geçen süreyi 200 ms lik sistem zamanı birimlerine dönüştürür.
                var gecerliSistemZamani = unchecked((uint)(1 + _sistemSaati.ElapsedMilliseconds / 200));
                
                if (!yonetici.BagliMi)
                {
                    continue;
                }

                try
                {
                    var paket1 = new Haberlesme1Paketi(17, 26, 5, -435, 7099, 1.27f, 42.68f); //dokumantasyonda belirtilen 5.veri 72635 int16 a sığmadığından 7099 yazildi.
                    var veri1 = HaberlesmePaket1Serilestiricisi.Serilestir(paket1);
                    await yonetici.GonderAsync(PaketKimligi.HaberlesmePaket1, veri1, cancellationToken);

                    var paket2 = new Haberlesme2Paketi(254, 176, -278, -65425, gecerliSistemZamani, 6541.3154);
                    var veri2 = HaberlesmePaket2Serilestiricisi.Serilestir(paket2);
                    await yonetici.GonderAsync(PaketKimligi.HaberlesmePaket2, veri2, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    System.Diagnostics.Debug.WriteLine($"Telemetri gonderimi hatasi: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal şekilde iptal edildi, herhangi bir işlem yapmaya gerek yok
        }
    }
    /// <summary>
    /// Channel üzerinden alınan komut ve ayar paketlerini sıralı işler simülatörün ayar durumunu günceller ve geri besleme üretir.
    /// </summary>
    private async Task PaketIslemeDongusuAsync(HaberlesmeYoneticisi yonetici, ChannelReader<AlinanPaket> paketOkuyucu, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var paket in paketOkuyucu.ReadAllAsync(cancellationToken))
            {
                try
                {
                    switch (paket.kimlik)
                    {
                        case PaketKimligi.KomutPaket:
                            var komut = KomutPaketSerilestiricisi.Deserilestir(paket.veri);
                            var geriBeslemeDegeri = 1.0f;
                            switch (komut.KomutTipi)
                            {
                                case KomutTipi.Komut1:
                                    _ayarlar[AyarTipi.Ayar1] = 1.0f;
                                    break;
                                case KomutTipi.Komut2:
                                    _ayarlar[AyarTipi.Ayar1] = 0.0f;
                                    break;
                                case KomutTipi.Komut3:
                                    _ayarlar[AyarTipi.Ayar1] = 0.0f;
                                    _ayarlar[AyarTipi.Ayar2] = 0.0f;
                                    _ayarlar[AyarTipi.Ayar3] = 0.0f;
                                    _ayarlar[AyarTipi.Ayar4] = 0.0f;
                                    break;
                                case KomutTipi.AyarSorgu1:
                                    geriBeslemeDegeri = _ayarlar[AyarTipi.Ayar1];
                                    break;
                                case KomutTipi.AyarSorgu2:
                                    geriBeslemeDegeri = _ayarlar[AyarTipi.Ayar2];
                                    break;
                                case KomutTipi.AyarSorgu3:
                                    geriBeslemeDegeri = _ayarlar[AyarTipi.Ayar3];
                                    break;
                                case KomutTipi.AyarSorgu4:
                                    geriBeslemeDegeri = _ayarlar[AyarTipi.Ayar4];
                                    break;
                                default:
                                    geriBeslemeDegeri = -1.0f;
                                    break;
                            }

                            var geriBeslemePaketi = new GeriBeslemePaketi((CevapTipi)komut.KomutTipi, geriBeslemeDegeri);
                            var geriBeslemeVeri = GeriBeslemePaketSerilestiricisi.Serilestir(geriBeslemePaketi);
                            await yonetici.GonderAsync(PaketKimligi.GeriBeslemePaket, geriBeslemeVeri, cancellationToken);
                            break;
                        case PaketKimligi.AyarPaket:
                            var ayar = AyarPaketSerilestiricisi.Deserilestir(paket.veri);
                            // Yalnızca tanımlı ayarlar ve 0/1 değerleri kabul edilir.
                            var gecerliMi = _ayarlar.ContainsKey(ayar.AyarTipi) && (ayar.Deger is 0.0f or 1.0f);
                            if (gecerliMi)
                            {
                                _ayarlar[ayar.AyarTipi] = ayar.Deger;
                            }
                            var ayarGeriBeslemePaketi = new GeriBeslemePaketi((CevapTipi)ayar.AyarTipi, gecerliMi ? ayar.Deger : -1.0f);
                            var ayarGeriBeslemeVeri = GeriBeslemePaketSerilestiricisi.Serilestir(ayarGeriBeslemePaketi);
                            await yonetici.GonderAsync(PaketKimligi.GeriBeslemePaket, ayarGeriBeslemeVeri, cancellationToken);
                            break;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
                {
                    Debug.WriteLine($"Paket isleme hatasi: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private bool BaslatilabilirMi() => !SunucuCalisiyor && !IslemSuruyor;

    private bool DurdurulabilirMi() => SunucuCalisiyor && !IslemSuruyor;
    
    public bool BaglantiAyarlariDegistirilebilir => !SunucuCalisiyor && !IslemSuruyor;
    
    public bool UdpHedefPortDegistirilebilir => UdpSecili && BaglantiAyarlariDegistirilebilir;
    
    /// <summary>
    /// Telemetri üretimini ve paket işleme döngüsünü sonlandırır event aboneliklerini kaldırır ve haberleşme kaynaklarını temizler.
    /// </summary>
    /// <param name="yonetici"></param>
    private async Task KaynaklariTemizleAsync(HaberlesmeYoneticisi? yonetici)
    {
        var cts = _telemetriCts;
        var telemetriTask = _telemetriTask;
        var paketIslemeTask = _paketIslemeTask;
        var kanal = _paketKanali;
        var handler = _paketAlindiIsleyicisi;

        _haberlesmeYoneticisi = null;
        _telemetriCts = null;
        _telemetriTask = null;
        _paketIslemeTask = null;
        _paketKanali = null;
        _paketAlindiIsleyicisi = null;

        if (yonetici is not null && handler is not null)
        {
            yonetici.PaketAlindi -= handler;
        }

        try
        {
            cts?.Cancel();
            kanal?.Writer.TryComplete();

            var tasks = new List<Task>();

            if (telemetriTask is not null)
            {
                tasks.Add(telemetriTask);
            }
            
            if (paketIslemeTask is not null)
            {
                tasks.Add(paketIslemeTask);
            }

            if (tasks.Count > 0)
            {
                await Task.WhenAll(tasks);
            }
        }
        finally
        {
            cts?.Dispose();

            if (yonetici is not null)
            {
                await yonetici.DisposeAsync();
            }
        }
    }
}