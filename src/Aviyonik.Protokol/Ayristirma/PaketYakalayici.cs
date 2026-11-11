using Aviyonik.Protokol.enums;
using Aviyonik.Protokol.Paketler;

namespace Aviyonik.Protokol.Ayristirma;

/// <summary>
/// Gelen byte akışını durum makinesi kullanarak ayrıştırır ve protokol formatına uygun paketleri yakalar.
/// </summary>
public sealed class PaketYakalayici
{
    public event Action<AlinanPaket>? PaketAlindi;
    public int GecerliPaketSayisi { get; private set; }
    public int GecersizPaketSayisi { get; private set; }
    
    private PaketKimligi _paketKimligi;
    private PaketYakalamaDurumu _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;

    private byte _beklenenVeriUzunlugu;
    private readonly byte[] _veriTamponu = new byte[byte.MaxValue];
    private readonly byte[] _crcTamponu = new byte[PaketBasligi.BaslikUzunlugu + byte.MaxValue];
    private int _alinanVeriSayisi;

    public void Besle(ReadOnlySpan<byte> veri)
    {
        foreach (var gelenByte in veri)
        {
            ByteIsle(gelenByte);
        }
    }
    
    /// <summary>
    /// Gelen byte'ı mevcut yakalama durumuna göre işler ve paket tamamlandığında aşamasına geçer.
    /// Paket sınırları sabit okuma boyutlarına göre değil senkronizasyon byte ları ve protokol başlığına göre belirlenir.
    /// </summary>
    /// <param name="gelenByte"></param>
    private void ByteIsle(byte gelenByte)
    {
        switch (_durum)
        {
            case PaketYakalamaDurumu.Senkron1Bekleniyor:
                if (gelenByte == PaketBasligi.Senkron1)
                {
                    _durum = PaketYakalamaDurumu.Senkron2Bekleniyor;
                }
                break;
            case PaketYakalamaDurumu.Senkron2Bekleniyor:
                if (gelenByte == PaketBasligi.Senkron2)
                {
                    _durum = PaketYakalamaDurumu.KimlikBekleniyor;
                }
                else if (gelenByte == PaketBasligi.Senkron1)
                {
                    // Geçersiz başlıktaki mevcut byte yeni bir paketin
                    // ilk senkronizasyon byte'ı olabileceğinden korunur.
                    _durum = PaketYakalamaDurumu.Senkron2Bekleniyor;
                    GecersizPaketSayisi++;
                }
                else
                {
                    _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                }
                break;
            case PaketYakalamaDurumu.KimlikBekleniyor:
                if (Enum.IsDefined(typeof(PaketKimligi), gelenByte))
                {
                    _paketKimligi = (PaketKimligi)gelenByte;
                    _durum = PaketYakalamaDurumu.UzunlukBekleniyor;
                }
                else if (gelenByte == PaketBasligi.Senkron1)
                {
                    _durum = PaketYakalamaDurumu.Senkron2Bekleniyor;
                    GecersizPaketSayisi++;
                }
                else
                {
                    _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                    GecersizPaketSayisi++;
                }
                break;
            case PaketYakalamaDurumu.UzunlukBekleniyor:
                if (PaketTanimlari.VeriUzunlugu(_paketKimligi) == gelenByte)
                {
                    _beklenenVeriUzunlugu = gelenByte;
                    _alinanVeriSayisi = 0;
                    _durum = PaketYakalamaDurumu.VeriBekleniyor;
                }
                else if (gelenByte == PaketBasligi.Senkron1)
                {
                    _durum = PaketYakalamaDurumu.Senkron2Bekleniyor;
                    GecersizPaketSayisi++;
                }
                else
                {
                    _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                    GecersizPaketSayisi++;
                }
                break;
            case PaketYakalamaDurumu.VeriBekleniyor:
                _veriTamponu[_alinanVeriSayisi] = gelenByte;
                _alinanVeriSayisi++;
                if (_alinanVeriSayisi == _beklenenVeriUzunlugu)
                {
                    _durum = PaketYakalamaDurumu.CrcBekleniyor;
                }
                break;
            // CRC-8; iki senkronizasyon byte'ı, paket kimliği, veri uzunluğu ve payload üzerinden hesaplanır.
            // Gelen CRC byte hesaplamaya dahil edilmez.
            case PaketYakalamaDurumu.CrcBekleniyor:
                _crcTamponu[0] = PaketBasligi.Senkron1;
                _crcTamponu[1] = PaketBasligi.Senkron2;
                _crcTamponu[2] = (byte)_paketKimligi;
                _crcTamponu[3] = _beklenenVeriUzunlugu;
                _veriTamponu.AsSpan(0, _alinanVeriSayisi).CopyTo(_crcTamponu.AsSpan(PaketBasligi.BaslikUzunlugu));
                var crc = Dogrulama.CRC8Hesaplayici.Hesapla(_crcTamponu.AsSpan(0, PaketBasligi.BaslikUzunlugu + _alinanVeriSayisi));
                if (crc == gelenByte)
                {
                    GecerliPaketSayisi++;
                    
                    // Paket verisi yeniden kullanılacak tampondan bağımsız tutulabilsin diye yeni bir byte dizisine kopyalanır.
                    var tamamlananPaket = new AlinanPaket(_paketKimligi, _veriTamponu.AsSpan(0, _alinanVeriSayisi).ToArray());
                    _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                    PaketAlindi?.Invoke(tamamlananPaket);
                }
                else
                {
                    GecersizPaketSayisi++;
                    _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                }
                break;
            default:
                _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
                break;
        }
    }
    /// <summary>
    /// Paket yakalama durumunu başlangıca döndürür.
    /// Geçerli ve geçersiz paket sayaçlarını sıfırlamaz.
    /// </summary>
    public void Sifirla()
    {
        _durum = PaketYakalamaDurumu.Senkron1Bekleniyor;
        _paketKimligi = default;
        _beklenenVeriUzunlugu = 0;
        _alinanVeriSayisi = 0;
    }

    /// <summary>
    /// UDP datagramının işlenmesini tamamlar.
    /// </summary>
    public void DatagramiSonlandir()
    {
        if (_durum != PaketYakalamaDurumu.Senkron1Bekleniyor)
        {
            GecersizPaketSayisi++;
        }
        
        Sifirla();
    }
}