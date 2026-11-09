using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;
using Aviyonik.Haberlesme.Tasiyicilar;

namespace Aviyonik.Haberlesme.Tests;

public class TcpIstemciTests
{
    [Fact]
    public async Task TcpIstemci_SunucuyaBaglanipVeriGonderebilmeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        await sunucu.BaslatAsync();

        await using var istemci = new TcpIstemciTasiyici("127.0.0.1", sunucu.DinlenenPort);

        var veriAlindi = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        sunucu.VeriAlindi += veri =>
        {
            veriAlindi.TrySetResult(veri.ToArray());
        };

        await istemci.BaslatAsync();

        Assert.True(istemci.BagliMi);

        byte[] gonderilen = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        await istemci.GonderAsync(gonderilen);

        var alinan = await veriAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(gonderilen, alinan);
        Assert.True(sunucu.BagliMi);

        await istemci.DurdurAsync();
        await sunucu.DurdurAsync();

        Assert.Equal(HaberlesmeDurumu.Durduruldu, istemci.Durum);

        Assert.Equal(HaberlesmeDurumu.Durduruldu, sunucu.Durum);
    }
    
    [Fact]
    public async Task TcpSunucu_IstemciTasiyicisinaVeriGonderebilmeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        await sunucu.BaslatAsync();

        await using var istemci = new TcpIstemciTasiyici("127.0.0.1", sunucu.DinlenenPort);

        var veriAlindi = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        istemci.VeriAlindi += veri =>
        {
            veriAlindi.TrySetResult(veri.ToArray());
        };

        await istemci.BaslatAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Sunucunun bağlantıyı kabul etmesini bekle.
        while (!sunucu.BagliMi)
        {
            await Task.Delay(10, cts.Token);
        }

        byte[] gonderilen = [0xA9, 0xE9, 0x07, 0x05, 0x14];

        await sunucu.GonderAsync(gonderilen);

        var alinan = await veriAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(gonderilen, alinan);
        Assert.True(istemci.BagliMi);

        await istemci.DurdurAsync();
        await sunucu.DurdurAsync();
    }
    
    [Fact]
    public async Task TcpSunucuKapaninca_IstemciBaglantiyiKaybetmeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        await sunucu.BaslatAsync();

        await using var istemci = new TcpIstemciTasiyici("127.0.0.1", sunucu.DinlenenPort);

        await istemci.BaslatAsync();

        Assert.True(istemci.BagliMi);

        await sunucu.DurdurAsync();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (istemci.BagliMi)
        {
            await Task.Delay(10, cts.Token);
        }

        Assert.False(istemci.BagliMi);
        Assert.Equal(HaberlesmeDurumu.Hata, istemci.Durum);

        await istemci.DurdurAsync();

        Assert.Equal(HaberlesmeDurumu.Durduruldu, istemci.Durum);
    }
    
    
    [Fact]
    public async Task TcpIstemci_BaglantiKoptuktanSonraYenidenBaglanabilmeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        await sunucu.BaslatAsync();
        
        var port = sunucu.DinlenenPort;

        await using var istemci = new TcpIstemciTasiyici("127.0.0.1", port);

        // İlk bağlantı
        await istemci.BaslatAsync();
        
        Assert.True(istemci.BagliMi);

        // Sunucu bağlantıyı sonlandırıyor.
        await sunucu.DurdurAsync();

        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            while (istemci.BagliMi)
            {
                await Task.Delay(10, cts.Token);
            }
        }

        Assert.Equal(HaberlesmeDurumu.Hata, istemci.Durum);

        // Eski bağlantının kaynaklarını temizle.
        await istemci.DurdurAsync();

        Assert.Equal(HaberlesmeDurumu.Durduruldu, istemci.Durum);
        
        // Sunucuyu aynı port üzerinde yeniden başlat.
        await using var yeniSunucu = new TcpSunucuTasiciyi(port);
        await yeniSunucu.BaslatAsync();

        // Aynı istemci nesnesiyle tekrar bağlan.
        await istemci.BaslatAsync();

        Assert.True(istemci.BagliMi);

        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            while (!yeniSunucu.BagliMi)
            {
                await Task.Delay(10, cts.Token);
            }
        }

        Assert.True(yeniSunucu.BagliMi);

        await istemci.DurdurAsync();
        await yeniSunucu.DurdurAsync();
        
        Assert.Equal(HaberlesmeDurumu.Durduruldu, istemci.Durum);

        Assert.Equal(HaberlesmeDurumu.Durduruldu, yeniSunucu.Durum);
    }
    
    [Fact]
    public async Task SunucuBaglantiyiKapattiginda_OturumSonlandi_BirKezYayinlanmali()
    {
        var oturumSayisi = 0;

        var oturumSonlandi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            await using var istemci = new TcpIstemciTasiyici("127.0.0.1", port);

            istemci.OturumSonlandi += () =>
            {
                if (Interlocked.Increment(ref oturumSayisi) == 1)
                {
                    oturumSonlandi.TrySetResult();
                }
            };

            var kabulTask = listener.AcceptTcpClientAsync();

            await istemci.BaslatAsync();

            using var sunucuBaglantisi = await kabulTask;

            // Sunucu bağlantıyı sonlandırıyor.
            sunucuBaglantisi.Dispose();

            await oturumSonlandi.Task.WaitAsync(TimeSpan.FromSeconds(5));

            // Receive loop'unun tamamlandığını da doğrula.
            Assert.Equal(1, Volatile.Read(ref oturumSayisi));

            // Stop sırasında aynı oturum için tekrar event yayınlanmamalı.
            await istemci.DurdurAsync();

            Assert.Equal(1, Volatile.Read(ref oturumSayisi));
        }
        finally
        {
            listener.Stop();
        }
    }
}