using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Aviyonik.Haberlesme.enums;
using Aviyonik.Haberlesme.Tasiyicilar;

namespace Aviyonik.Haberlesme.Tests;

public class UdpTasiyiciTests
{
    [Fact]
    public async Task UdpTasiyicilar_BirbirlerineDatagramGonderebilmeli()
    {
        var arayuzPort = BosUdpPortBul();
        
        var simulatorPort = BosUdpPortBul();
        
        while (simulatorPort == arayuzPort)
        {
            simulatorPort = BosUdpPortBul();
        }
        
        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);

        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);

        await using var arayuz = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);

        await using var simulator = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        var arayuzVeriAlindi = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        var simulatorVeriAlindi = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        arayuz.VeriAlindi += veri => arayuzVeriAlindi.TrySetResult(veri.ToArray());

        simulator.VeriAlindi += veri => simulatorVeriAlindi.TrySetResult(veri.ToArray());

        await arayuz.BaslatAsync();
        await simulator.BaslatAsync();

        Assert.True(arayuz.BagliMi);
        Assert.True(simulator.BagliMi);

        byte[] komut = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        await arayuz.GonderAsync(komut);

        var simulatorunAldigi = await simulatorVeriAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(komut, simulatorunAldigi);

        byte[] geriBesleme = [0xA9, 0xE9, 0x07, 0x05, 0x14];

        await simulator.GonderAsync(geriBesleme);

        var arayuzunAldigi = await arayuzVeriAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(geriBesleme, arayuzunAldigi);

        await arayuz.DurdurAsync();
        await simulator.DurdurAsync();

        Assert.Equal(HaberlesmeDurumu.Durduruldu, arayuz.Durum);

        Assert.Equal(HaberlesmeDurumu.Durduruldu, simulator.Durum);
    }
    
    
    [Fact]
    public async Task UdpTasiyici_YanlisEndpointtenGelenDatagramiReddetmeli()
    {
        var arayuzPort = BosUdpPortBul();
        var simulatorPort = BosUdpPortBul();

        while (simulatorPort == arayuzPort)
        {
            simulatorPort = BosUdpPortBul();
        }
        
        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);

        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);

        await using var arayuz = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);

        await using var simulator = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        using var izinsizGonderici = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));

        var alinanVeriler = new List<byte[]>();

        arayuz.VeriAlindi += veri =>
        {
            lock (alinanVeriler)
            {
                alinanVeriler.Add(veri.ToArray());
            }
        };

        await arayuz.BaslatAsync();
        await simulator.BaslatAsync();

        byte[] izinsizVeri = [0xAA, 0xBB, 0xCC];

        await izinsizGonderici.SendAsync(izinsizVeri, arayuzEndPoint);

        // UDP'de datagramın işlenmesi asenkrondur.
        await Task.Delay(200);

        lock (alinanVeriler)
        {
            Assert.Empty(alinanVeriler);
        }

        byte[] izinliVeri = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        var izinliVeriAlindi = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);

        arayuz.VeriAlindi += veri => izinliVeriAlindi.TrySetResult(veri.ToArray());

        await simulator.GonderAsync(izinliVeri);

        var alinan = await izinliVeriAlindi.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(izinliVeri, alinan);

        lock (alinanVeriler)
        {
            Assert.Single(alinanVeriler);
            Assert.Equal(izinliVeri, alinanVeriler[0]);
        }

        await arayuz.DurdurAsync();
        await simulator.DurdurAsync();
    }

    [Fact]
    public async Task UdpTasiyici_DurdurulduktanSonraYenidenBaslatilabilmeli()
    {
        var arayuzPort = BosUdpPortBul();
        
        var simulatorPort = BosUdpPortBul();
        
        while (simulatorPort == arayuzPort)
        {
            simulatorPort = BosUdpPortBul();
        }
        
        var arayuzEndPoint = new IPEndPoint(IPAddress.Loopback, arayuzPort);
        var simulatorEndPoint = new IPEndPoint(IPAddress.Loopback, simulatorPort);
        
        await using var arayuz = new UdpTasiyici(arayuzEndPoint, simulatorEndPoint);
        
        await using var simulator = new UdpTasiyici(simulatorEndPoint, arayuzEndPoint);

        var alinanVeriler = Channel.CreateUnbounded<byte[]>();
        
        simulator.VeriAlindi += veri => alinanVeriler.Writer.TryWrite(veri.ToArray());
        
        await arayuz.BaslatAsync();
        await simulator.BaslatAsync();
        
        Assert.True(arayuz.BagliMi);
        Assert.True(simulator.BagliMi);
        
        byte[] komut = [0xA9, 0xE9, 0x06, 0x01, 0x07];

        await arayuz.GonderAsync(komut);

        var ilkAlinan = await alinanVeriler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(komut, ilkAlinan);
        
        await arayuz.DurdurAsync();
        await simulator.DurdurAsync();
        
        Assert.Equal(HaberlesmeDurumu.Durduruldu, arayuz.Durum);
        Assert.Equal(HaberlesmeDurumu.Durduruldu, simulator.Durum);
        
        Assert.False(arayuz.BagliMi);
        Assert.False(simulator.BagliMi);
        
        Assert.False(alinanVeriler.Reader.TryRead(out _));
        
        await arayuz.BaslatAsync();
        await simulator.BaslatAsync();
        
        Assert.True(arayuz.BagliMi);
        Assert.True(simulator.BagliMi);
        
        byte[] komut2 = [0xA9, 0xE9, 0x06, 0x01, 0x0D];

        await arayuz.GonderAsync(komut2);

        var ikinciAlinan = await alinanVeriler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(komut2, ikinciAlinan);
        
        await arayuz.DurdurAsync();
        await arayuz.DurdurAsync();
        
        await simulator.DurdurAsync();
        await simulator.DurdurAsync();
        
        Assert.Equal(HaberlesmeDurumu.Durduruldu, arayuz.Durum);
        Assert.Equal(HaberlesmeDurumu.Durduruldu, simulator.Durum);
        
        Assert.False(arayuz.BagliMi);
        Assert.False(simulator.BagliMi);
    }
    
    [Fact]
    public async Task UdpVeriAlisverisinde_OturumSonlandi_Yayinlanmamali()
    {
        var portA = BosUdpPortBul();
        var portB = BosUdpPortBul();

        while (portA == portB)
        {
            portB = BosUdpPortBul();
        }

        var endpointA = new IPEndPoint(IPAddress.Loopback, portA);
        var endpointB = new IPEndPoint(IPAddress.Loopback, portB);

        await using var tasiyiciA = new UdpTasiyici(endpointA, endpointB);
        await using var tasiyiciB = new UdpTasiyici(endpointB, endpointA);

        var oturumSayisi = 0;

        var alinanVeriler = Channel.CreateUnbounded<byte[]>();

        tasiyiciB.OturumSonlandi += () => Interlocked.Increment(ref oturumSayisi);

        tasiyiciB.VeriAlindi += veri => alinanVeriler.Writer.TryWrite(veri.ToArray());

        await tasiyiciA.BaslatAsync();
        await tasiyiciB.BaslatAsync();

        var gonderilen = new byte[] { 0xA9, 0xE9, 0x06, 0x01, 0x07 };

        await tasiyiciA.GonderAsync(gonderilen);

        var alinan = await alinanVeriler.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(gonderilen, alinan);
        Assert.Equal(0, Volatile.Read(ref oturumSayisi));

        await tasiyiciA.DurdurAsync();
        await tasiyiciB.DurdurAsync();

        Assert.Equal(0, Volatile.Read(ref oturumSayisi));
    }


    private static int BosUdpPortBul()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));

        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}