using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Aviyonik.Haberlesme.Tasiyicilar;
using Aviyonik.Protokol.Ayristirma;
using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;
using Aviyonik.Protokol.Serilestirme;

namespace Aviyonik.Haberlesme.Tests;

public class HaberlesmeyoneticisiTests
{
    [Fact]
    public async Task HaberlesmeYoneticisi_DurdurulupYenidenBaslatildiginda_PaketAlabilmeli()
    {
        var arayuzPort = BosUdpPortBul();
        var simulatorPort = BosUdpPortBul();

        while (simulatorPort == arayuzPort)
        {
            simulatorPort = BosUdpPortBul();
        }

        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);

        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);

        await using var arayuzTasiyici = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);

        await using var simulatorTasiyici = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        var yakalayici = new PaketYakalayici();

        await using var yonetici = new HaberlesmeYoneticisi(arayuzTasiyici, yakalayici);

        var alinanPaketler = Channel.CreateUnbounded<AlinanPaket>();

        yonetici.PaketAlindi += paket =>
        {
            alinanPaketler.Writer.TryWrite(paket);
        };

        // İlk başlatma
        await yonetici.BaslatAsync();
        await simulatorTasiyici.BaslatAsync();

        // İlk geçerli paket
        var ilkPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        await simulatorTasiyici.GonderAsync(ilkPaket);

        var alinan1 = await alinanPaketler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(PaketKimligi.KomutPaket, alinan1.kimlik);
        Assert.Equal([0x07], alinan1.veri);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);

        // Durdurma
        await yonetici.DurdurAsync();
        await simulatorTasiyici.DurdurAsync();

        Assert.False(arayuzTasiyici.BagliMi);
        Assert.False(simulatorTasiyici.BagliMi);

        // Yeniden başlatma: aynı yönetici, aynı parser
        await yonetici.BaslatAsync();
        await simulatorTasiyici.BaslatAsync();

        // İkinci geçerli paket
        var ikinciPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x0D]);

        await simulatorTasiyici.GonderAsync(ikinciPaket);

        var alinan2 = await alinanPaketler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(PaketKimligi.KomutPaket, alinan2.kimlik);
        Assert.Equal([0x0D], alinan2.veri);
        Assert.Equal(2, yakalayici.GecerliPaketSayisi);

        // Son durdurma
        await yonetici.DurdurAsync();
        await simulatorTasiyici.DurdurAsync();

        Assert.False(arayuzTasiyici.BagliMi);
        Assert.False(simulatorTasiyici.BagliMi);
    }
    
    [Fact]
    public async Task YeniTcpOturumu_EskiOturumunEksikPaketindenEtkilenmemeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        var yakalayici = new PaketYakalayici();

        await using var yonetici = new HaberlesmeYoneticisi(sunucu, yakalayici);

        var alinanPaketler = Channel.CreateUnbounded<AlinanPaket>();

        var oturumSonlandi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var ilkParcaAlindi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        yonetici.PaketAlindi += paket => alinanPaketler.Writer.TryWrite(paket);

        sunucu.VeriAlindi += _ => ilkParcaAlindi.TrySetResult();

        sunucu.OturumSonlandi += () => oturumSonlandi.TrySetResult();

        await yonetici.BaslatAsync();

        var port = sunucu.DinlenenPort;

        // CLIENT A: Eksik paket gönderiyor.
        using (var clientA = new TcpClient())
        {
            await clientA.ConnectAsync(IPAddress.Loopback, port);

            var eksikPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

            // Sync + ID + Length: CRC ve payload eksik.
            await clientA.GetStream().WriteAsync(eksikPaket.AsMemory(0, 4));

            await ilkParcaAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        // Client A'nın oturumu tamamen sonlanmalı.
        await oturumSonlandi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // CLIENT B: Tam ve geçerli paket gönderiyor.
        using (var clientB = new TcpClient())
        {
            await clientB.ConnectAsync(IPAddress.Loopback, port);

            var tamPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x0D]);

            await clientB.GetStream().WriteAsync(tamPaket);

            var alinan = await alinanPaketler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(PaketKimligi.KomutPaket, alinan.kimlik);
            Assert.Equal([0x0D], alinan.veri);
        }

        Assert.Equal(1, yakalayici.GecerliPaketSayisi);

        await yonetici.DurdurAsync();
    }
    
    [Fact]
    public async Task EksikDatagram_DevamByteLariylaBirlesmemeli()
    {
        var arayuzPort = BosUdpPortBul();
        var simulatorPort = BosUdpPortBul();

        while (arayuzPort == simulatorPort)
        {
            simulatorPort = BosUdpPortBul();
        }

        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);
        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);

        var alici = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);

        await using var gonderici = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        var yakalayici = new PaketYakalayici();

        await using var yonetici = new HaberlesmeYoneticisi(alici, yakalayici);

        var alinanPaketler = Channel.CreateUnbounded<AlinanPaket>();
        var islenenDatagramlar = Channel.CreateUnbounded<bool>();

        yonetici.PaketAlindi += paket => alinanPaketler.Writer.TryWrite(paket);

        // Yönetici handler'ından sonra çalışır.
        alici.VeriAlindi += _ => islenenDatagramlar.Writer.TryWrite(true);

        await yonetici.BaslatAsync();
        await gonderici.BaslatAsync();

        var paket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        // Datagram A: yalnızca header
        await gonderici.GonderAsync(paket.AsMemory(0, 4));

        await islenenDatagramlar.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        // Datagram B: yalnızca payload + CRC
        await gonderici.GonderAsync(paket.AsMemory(4));

        await islenenDatagramlar.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0, yakalayici.GecerliPaketSayisi);
        Assert.False(alinanPaketler.Reader.TryRead(out _));

        await yonetici.DurdurAsync();
        await gonderici.DurdurAsync();
    }

    [Fact]
    public async Task EksikDatagramdanSonra_TamPaketDogruAyrismali()
    {
        var arayuzPort = BosUdpPortBul();
        var simulatorPort = BosUdpPortBul();

        while (arayuzPort == simulatorPort)
        {
            simulatorPort = BosUdpPortBul();
        }
        
        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);
        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);

        var alici = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);

        await using var gonderici = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        var yakalayici = new PaketYakalayici();

        await using var yonetici = new HaberlesmeYoneticisi(alici, yakalayici);

        var alinanPaketler = Channel.CreateUnbounded<AlinanPaket>();
        var islenenDatagramlar = Channel.CreateUnbounded<bool>();

        yonetici.PaketAlindi += paket => alinanPaketler.Writer.TryWrite(paket);

        alici.VeriAlindi += _ => islenenDatagramlar.Writer.TryWrite(true);

        await yonetici.BaslatAsync();
        await gonderici.BaslatAsync();

        var eksikPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x07]);

        var tamPaket = PaketSerilestiricisi.Serilestir(PaketKimligi.KomutPaket, [0x0D]);

        // Datagram A: eksik paket
        await gonderici.GonderAsync(eksikPaket.AsMemory(0, 4));

        await islenenDatagramlar.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        // Datagram B: tam ve geçerli paket
        await gonderici.GonderAsync(tamPaket);

        await islenenDatagramlar.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        var alinan = await alinanPaketler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(PaketKimligi.KomutPaket, alinan.kimlik);
        Assert.Equal([0x0D], alinan.veri);
        Assert.Equal(1, yakalayici.GecerliPaketSayisi);
        Assert.False(alinanPaketler.Reader.TryRead(out _));

        await yonetici.DurdurAsync();
        await gonderici.DurdurAsync();
    }
    

    private static int BosUdpPortBul()
    {
        using var udp = new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback, 0));

        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}