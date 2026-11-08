using System.Net;
using System.Net.Sockets;
using Aviyonik.Haberlesme.enums;
using Aviyonik.Haberlesme.Tasiyicilar;

namespace Aviyonik.Haberlesme.Tests;

public class TcpSunucuTests
{
    [Fact]
    public async Task TcpSunucu_BaslatDurdurTekrarBaslat_BasariliOlmali()
    {
        // Port 0: İşletim sistemi kullanılabilir bir port seçer.
        await using var sunucu = new TcpSunucuTasiciyi(0);

        await sunucu.BaslatAsync();

        Assert.Equal(HaberlesmeDurumu.Dinleniyor, sunucu.Durum);

        Assert.False(sunucu.BagliMi);

        await sunucu.DurdurAsync();

        Assert.Equal(HaberlesmeDurumu.Durduruldu, sunucu.Durum);

        await sunucu.DurdurAsync();

        await sunucu.BaslatAsync();

        Assert.Equal(HaberlesmeDurumu.Dinleniyor, sunucu.Durum);

        await sunucu.DurdurAsync();
    }
    
    [Fact]
    public async Task TcpSunucu_IstemcidenGelenVeriyiAlmali()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);

        var alinanVeri = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        sunucu.VeriAlindi += veri =>
        {
            alinanVeri.TrySetResult(veri.ToArray());
        };

        await sunucu.BaslatAsync();

        using var istemci = new TcpClient();

        await istemci.ConnectAsync(IPAddress.Loopback, sunucu.DinlenenPort);

        byte[] gonderilenVeri = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        await istemci.GetStream().WriteAsync(gonderilenVeri);

        var sonuc = await alinanVeri.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(gonderilenVeri, sonuc);
        Assert.True(sunucu.BagliMi);

        await sunucu.DurdurAsync();
    }
    
    [Fact]
    public async Task TcpSunucu_IstemciyeVeriGonderebilmeli()
    {
        await using var sunucu = new TcpSunucuTasiciyi(0);
        await sunucu.BaslatAsync();

        using var istemci = new TcpClient();

        await istemci.ConnectAsync(IPAddress.Loopback, sunucu.DinlenenPort);

        // Sunucunun bağlantıyı kabul etmesini bekle.
        // Şimdilik durum kontrolü kullanıyoruz.
        await Task.Run(async () =>
        {
            while (!sunucu.BagliMi)
            {
                await Task.Delay(10);
            }
        }).WaitAsync(TimeSpan.FromSeconds(5));

        byte[] gonderilenVeri = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        await sunucu.GonderAsync(gonderilenVeri);

        var buffer = new byte[gonderilenVeri.Length];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await istemci.GetStream().ReadExactlyAsync(buffer, cts.Token);

        Assert.Equal(gonderilenVeri, buffer);

        await sunucu.DurdurAsync();
    }
}