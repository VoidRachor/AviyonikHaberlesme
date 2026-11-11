# Aviyonik Haberleşme ve Test Otomasyonu Uygulaması

## 1. Proje Hakkında

Bu proje, bir aviyonik ünite ile kullanıcı arayüzü arasındaki haberleşmeyi simüle etmek amacıyla **C# / .NET 8 ve WPF** kullanılarak geliştirilmiştir.

Uygulama iki ayrı masaüstü programından oluşmaktadır:

- **Aviyonik Ünite Simülatörü:** Telemetri verilerini üretir, gelen komut ve ayar paketlerini işler ve geri besleme gönderir.
- **Kullanıcı Arayüzü:** Simülatöre bağlanır, telemetri verilerini görüntüler, komut ve ayar gönderir, haberleşme testlerini çalıştırır ve sonuçları raporlar.

TCP ve UDP haberleşme seçenekleri desteklenmektedir. İki uygulama ortak protokol ve haberleşme kütüphanelerini kullanmaktadır.

### Temel özellikler

- TCP ve UDP üzerinden haberleşme
- Binary paket oluşturma ve ayrıştırma
- Little Endian veri düzeni
- CRC-8/ATM ile paket bütünlüğü kontrolü
- Durum makinesiyle byte bazlı paket yakalama
- Geçerli ve geçersiz paket sayaçları
- 200 ms aralıklarla telemetri üretimi
- Komut ve ayar gönderimi, geri besleme kontrolü
- JSONL formatında telemetri kaydı
- Telemetri kayıtlarının oynatılması, duraklatılması ve durdurulması
- MATLAB MAT-File v5 formatına veri aktarımı
- JSON tabanlı otomasyon testleri
- Otomasyon testlerini başlatma, duraklatma, sürdürme ve durdurma
- PDF test sonuç raporları

---

## 2. Gereksinimler

Uygulamalar Windows işletim sisteminde çalışacak şekilde geliştirilmiştir.

Kaynak koddan derlemek için:

- Windows 10/11
- .NET 8 SDK
- Visual Studio 2022 veya .NET 8 destekleyen bir IDE
- WPF geliştirme desteği

Derlenmiş uygulamaları çalıştırmak için kullanılan yayınlama biçimine bağlı olarak uygun .NET 8 Desktop Runtime gerekebilir.

## 3. Uygulamaların Çalıştırılması

İki uygulama aynı bilgisayarda çalıştırılabilir.

### Adım 1 — Aviyonik Ünite Simülatörünü başlatın

`Aviyonik.Simulator.exe` uygulamasını açın.

1. Haberleşme türünü TCP veya UDP olarak seçin.
2. Kullanılacak port bilgilerini kontrol edin.
3. **Başlat** butonuna basın.
4. Haberleşme durumunun başarılı şekilde başlatıldığını doğrulayın.

Varsayılan portlar:

| Parametre | Değer |
|---|---|
| TCP sunucu portu | 5000 |
| UDP simülatör yerel portu | 5000 |
| UDP simülatör hedef portu | 5001 |

Simülatör aktifken 200 ms aralıklarla iki farklı telemetri paketi üretir.

### Adım 2 — Kullanıcı Arayüzünü başlatın

`Aviyonik.KullaniciArayuzu.exe` uygulamasını açın.

1. IP adresini `127.0.0.1` olarak belirleyin.
2. Simülatörde seçilen haberleşme türünün aynısını seçin.
3. Port bilgilerini kontrol edin.
4. **Bağlan** butonuna basın.
5. Bağlantı durumunu ve gelen paketleri kontrol edin.

Varsayılan bağlantı ayarları:

| Parametre | Değer |
|---|---|
| IP adresi | 127.0.0.1 |
| TCP hedef portu | 5000 |
| UDP hedef portu | 5000 |
| UDP kullanıcı arayüzü yerel portu | 5001 |

## 3. Komut ve Ayar İşlemleri

Kullanıcı arayüzünden simülatöre komut ve ayar paketleri gönderilebilir.

Desteklenen işlemler arasında ışık kontrolleri, ayar değişiklikleri ve mevcut ayar durumlarının sorgulanması bulunmaktadır.

### Komut gönderimi

1. Simülatörle bağlantı kurun.
2. Kullanıcı arayüzündeki ilgili komut butonuna basın.
3. Komut paketinin simülatöre gönderilmesini bekleyin.
4. Simülatörden gelen geri beslemeyi kontrol edin.

Komut işlemlerinden sonra ilgili durum sorgulanarak kullanıcı arayüzündeki gösterim güncellenir.

### Ayar gönderimi

1. İlgili ayar kontrolünü kullanın.
2. Ayar paketi simülatöre gönderilir.
3. Simülatör gönderilen değeri doğrular.
4. Geri besleme paketi kullanıcı arayüzüne iletilir.
5. Ayar durumu alınan geri beslemeye göre güncellenir.

Ayarlar için `0` ve `1` değerleri desteklenmektedir. Geçersiz değerler simülatör tarafından uygulanmaz.

Aynı ayara ait geri besleme beklenirken tekrar gönderim yapılması engellenir.

---

## 4. Otomasyon Testleri

Uygulama, JSON dosyalarıyla tanımlanan otomasyon test senaryolarını desteklemektedir.

Testler kullanıcı arayüzündeki **AutomationId** değerleri üzerinden ilgili kontrolleri hedefler. Kontrollerin MVVM komutları çalıştırılır ve haberleşme sonucunda beklenen paketler doğrulanır.

### Desteklenen test adımları

| Test tipi | Açıklama |
|---|---|
| `HaberlesmeKontrol` | Beklenen telemetri paketlerinin belirtilen süre içerisinde alındığını doğrular. |
| `KomutGonder` | AutomationId ile belirtilen komutu çalıştırır ve beklenen geri beslemeyi kontrol eder. |
| `AyarGonder` | Belirtilen ayar değerini gönderir ve beklenen geri beslemeyi doğrular. |

### Varsayılan test senaryosu

Uygulama, `Test/varsayilan-test.json` dosyasını kullanır.

Varsayılan senaryo üç adımdan oluşmaktadır:

**T01 — Haberleşme kontrolü**

Haberleşme Paket 1 ve Haberleşme Paket 2'nin alındığını doğrular.

**T02 — Komut gönderimi**

`BtnLandingLightsOn` AutomationId değerine sahip kontrol üzerinden komut gönderir. Beklenen geri besleme `Komut1` ve `1` değeridir.

**T03 — Ayar gönderimi**

`ChkTaxiLights` AutomationId değerine sahip kontrol üzerinden ayar gönderir. Beklenen geri besleme `Ayar2` ve `1` değeridir.

### Otomasyon testi nasıl çalıştırılır?

1. Aviyonik Ünite Simülatörünü başlatın.
2. Kullanıcı Arayüzünü açın ve simülatöre bağlanın.
3. Otomasyon test bölümüne gidin.
4. **Test Başlat** butonuna basın.
5. Test adımlarının sonuçlarını ekrandan takip edin.
6. Test tamamlandığında genel sonucu ve oluşturulan PDF raporunu kontrol edin.

Test sırasında manuel kontroller devre dışı bırakılarak kullanıcı işlemlerinin test akışına müdahale etmesi önlenir.

### Test kontrol işlemleri

- **Başlat:** Varsayılan senaryoyu okuyarak doğrular ve testleri çalıştırır.
- **Duraklat:** Aktif adımın tamamlanmasının ardından sonraki adıma geçilmesini bekletir.
- **Devam Et:** Duraklatılan testin sonraki adımlarla devam etmesini sağlar.
- **Durdur:** Test yürütmesine iptal isteği gönderir.

Bir test adımı başarısız olduğunda sonuç kaydedilir ve sonraki adımlar çalıştırılmaya devam edilir.

İptal edilen testlerde tamamlanmış adımların sonuçları korunur.

### JSON senaryosunun düzenlenmesi

Otomasyon testleri, `Test/varsayilan-test.json` dosyası üzerinden yapılandırılır. Bu dosya kullanıcı tarafından düzenlenerek mevcut test adımları değiştirilebilir, yeni adımlar eklenebilir veya gereksiz adımlar kaldırılabilir.

Uygulama test başlatıldığında bu dosyayı yeniden okur. Değişikliklerin uygulanması için uygulamayı yeniden başlatmak gerekmez.

#### JSON dosyasının yapısı

```json
{
  "TestAdi": "Aviyonik Haberleşme Testi",
  "Adimlar": [
    {
      "Id": "T01",
      "Tip": "HaberlesmeKontrol",
      "Aciklama": "Telemetri paketlerinin alındığını doğrula",
      "BeklenenPaketler": [3, 4],
      "ZamanAsimiMs": 5000
    },
    {
      "Id": "T02",
      "Tip": "KomutGonder",
      "Aciklama": "İniş ışıklarını aç",
      "AutomationId": "BtnLandingLightsOn",
      "BeklenenGeriBesleme": {
        "CevapTipi": "Komut1",
        "CevapDegeri": 1.0
      },
      "ZamanAsimiMs": 3000
    },
    {
      "Id": "T03",
      "Tip": "AyarGonder",
      "Aciklama": "Taksi ışıklarını aç",
      "AutomationId": "ChkTaxiLights",
      "GonderilenDeger": 1.0,
      "BeklenenGeriBesleme": {
        "CevapTipi": "Ayar2",
        "CevapDegeri": 1.0
      },
      "ZamanAsimiMs": 3000
    }
  ]
}
```

#### Alanların açıklamaları ve geçerli değerleri

| Alan | Geçerli değerler | Açıklama |
|---|---|---|
| `TestAdi` | Boş olmayan metin | Test senaryosunun adı |
| `Adimlar` | En az bir test adımı içeren JSON dizisi | Sırayla çalıştırılacak adımlar |
| `Id` | Benzersiz, boş olmayan metin (`"T01"`, `"T02"`) | Test adımının kimliği |
| `Tip` | `"HaberlesmeKontrol"`, `"KomutGonder"`, `"AyarGonder"` | Testin çalışma türü |
| `Aciklama` | Metin | Test sonucunda görüntülenecek açıklama |
| `AutomationId` | WPF kontrolünde tanımlı AutomationId | Komut veya ayar gönderilecek kontrol |
| `BeklenenPaketler` | Paket kimliklerini içeren tam sayı dizisi (`[3, 4]`) | Alınması beklenen telemetri paketleri |
| `BeklenenGeriBesleme` | `CevapTipi` ve `CevapDegeri` içeren JSON nesnesi | Gönderim sonrasında beklenen cevap |
| `GonderilenDeger` | `0` veya `1` | Ayar gönderiminde kullanılacak değer |
| `ZamanAsimiMs` | Sıfırdan büyük tam sayı (`3000`, `5000`) | Beklenen paket veya geri besleme için milisaniye cinsinden zaman aşımı |

#### 1. HaberlesmeKontrol

Bu test tipi, belirli paket kimliklerine sahip telemetri paketlerinin belirtilen süre içerisinde alınıp alınmadığını kontrol eder.

Örnek:

```json
{
  "Id": "T01",
  "Tip": "HaberlesmeKontrol",
  "Aciklama": "Her iki telemetri paketini doğrula",
  "BeklenenPaketler": [3, 4],
  "ZamanAsimiMs": 5000
}
```

`BeklenenPaketler` alanındaki değerler:

- `3`: Haberleşme Paket 1
- `4`: Haberleşme Paket 2

`[3, 4]` kullanıldığında iki paket türünün de alınması gerekir. Yalnızca Paket 1 kontrol edilecekse `[3]`, yalnızca Paket 2 kontrol edilecekse `[4]` kullanılabilir.

Aynı paket türünün birden fazla kez gelmesi, diğer beklenen paket türünün yerine geçmez.

`ZamanAsimiMs: 5000`, beklenen paketlerin alınması için en fazla 5 saniye bekleneceğini ifade eder.

#### 2. KomutGonder

Bu test tipi, belirtilen AutomationId değerine sahip WPF butonunun asenkron komutunu çalıştırır ve simülatörden beklenen geri beslemenin gelmesini kontrol eder.

Örnek:

```json
{
  "Id": "T02",
  "Tip": "KomutGonder",
  "Aciklama": "İniş ışıklarını aç",
  "AutomationId": "BtnLandingLightsOn",
  "BeklenenGeriBesleme": {
    "CevapTipi": "Komut1",
    "CevapDegeri": 1.0
  },
  "ZamanAsimiMs": 3000
}
```

Bu örnekte:

1. `BtnLandingLightsOn` kimliğine sahip buton bulunur.
2. Butonun bağlı olduğu asenkron komut çalıştırılır.
3. Simülatörden geri besleme beklenir.
4. Gelen paketin `CevapTipi` değeri `Komut1`, `CevapDegeri` değeri `1.0` ise adım başarılı olur.
5. Belirtilen süre içinde eşleşen geri besleme alınmazsa adım başarısız olur.

`AutomationId`, kullanıcı arayüzündeki XAML tanımında bulunan değerle birebir eşleşmelidir.

#### 3. AyarGonder

Bu test tipi, belirtilen ayar kontrolü üzerinden simülatöre `0` veya `1` değerini gönderir ve beklenen geri beslemeyi doğrular.

Örnek:

```json
{
  "Id": "T03",
  "Tip": "AyarGonder",
  "Aciklama": "Taksi ışıklarını aç",
  "AutomationId": "ChkTaxiLights",
  "GonderilenDeger": 1.0,
  "BeklenenGeriBesleme": {
    "CevapTipi": "Ayar2",
    "CevapDegeri": 1.0
  },
  "ZamanAsimiMs": 3000
}
```

`GonderilenDeger` için:

| Değer | Anlamı |
|---|---|
| `0` veya `0.0` | İlgili ayarı kapat |
| `1` veya `1.0` | İlgili ayarı aç |

`BeklenenGeriBesleme` içindeki `CevapDegeri`, gönderilen değerle uyumlu olacak şekilde belirlenmelidir.

Örneğin taksi ışıklarını kapatmak için:

```json
{
  "Id": "T04",
  "Tip": "AyarGonder",
  "Aciklama": "Taksi ışıklarını kapat",
  "AutomationId": "ChkTaxiLights",
  "GonderilenDeger": 0.0,
  "BeklenenGeriBesleme": {
    "CevapTipi": "Ayar2",
    "CevapDegeri": 0.0
  },
  "ZamanAsimiMs": 3000
}
```

#### 4. BeklenenGeriBesleme

`BeklenenGeriBesleme` iki alandan oluşur:

```json
{
  "CevapTipi": "Ayar2",
  "CevapDegeri": 1.0
}
```

- `CevapTipi`: Gelen geri besleme paketindeki cevap türü. Protokolde tanımlı `CevapTipi` enum değerlerinden biri olmalıdır.
- `CevapDegeri`: Beklenen sayısal cevap değeridir.

Komut gönderiminde ilgili `Komut1`, `Komut2`, `Komut3` gibi cevap tipleri; ayar gönderiminde `Ayar1`, `Ayar2`, `Ayar3`, `Ayar4` kullanılır.

Simülatör geçerli işlemler için `0.0` veya `1.0` değerleri döndürebilir. Geçersiz komut veya ayar durumlarında `-1.0` geri beslemesi üretilebilir.

Testin başarılı sayılması için **hem `CevapTipi` hem de `CevapDegeri` birebir eşleşmelidir.**

#### 5. Zaman aşımı ve test sonuçları

`ZamanAsimiMs` milisaniye cinsindendir:

| Değer | Bekleme süresi |
|---|---|
| `1000` | 1 saniye |
| `3000` | 3 saniye |
| `5000` | 5 saniye |
| `10000` | 10 saniye |

Haberleşme kontrolünde beklenen paketlerin alınması, komut ve ayar testlerinde ise komutun çalıştırılmasından sonra beklenen geri beslemenin gelmesi için bu süre kullanılır.

Bir adım zaman aşımına uğrarsa başarısız olarak kaydedilir. Diğer test adımları çalıştırılmaya devam edilir.

#### 6. Senaryo doğrulama kuralları

Test başlatılmadan önce JSON senaryosu doğrulanır.

Aşağıdaki durumlarda test başlatılmaz:

- Test adının boş olması
- Test adımlarının bulunmaması
- Adım kimliğinin boş veya tekrarlanmış olması
- Desteklenmeyen test tipi kullanılması
- `ZamanAsimiMs` değerinin sıfır veya negatif olması
- Komut veya ayar testlerinde `AutomationId` alanının eksik olması
- Ayar testlerinde `GonderilenDeger` değerinin `0` veya `1` dışında olması

Ayrıca çalıştırma sırasında hedef kontrolün bulunamaması, devre dışı olması veya beklenen geri beslemenin gelmemesi ilgili test adımının başarısız olmasına neden olur.

**Önemli:** JSON senaryoları, uygulamada tanımlanmış komutları ve kontrolleri kullanabilir. JSON dosyasına yeni bir `Tip` veya mevcut olmayan bir `AutomationId` eklemek uygulamaya yeni işlev kazandırmaz.

**Not:** Otomasyon fiziksel fare tıklaması simüle etmez. AutomationId üzerinden bulunan WPF kontrollerinin ilgili MVVM komutlarını çalıştırır ve haberleşme sonucunu doğrular.

---

## 5. PDF Test Raporları

Otomasyon testi tamamlandığında PDF raporu oluşturulur.

Rapor içerisinde:

- Test adı ve çalıştırma kimliği
- Başlangıç ve bitiş zamanları
- Testin genel sonucu
- Planlanan test adımları
- Her adımın başarılı veya başarısız durumu
- Hata ve açıklama mesajları
- Başarılı ve başarısız adım sayıları

bulunur.

Raporlar `Test/Raporlar` klasörüne kaydedilir.

Test başarısız olsa veya yürütme sırasında iptal edilse de elde edilen sonuçlar raporlanabilir. Geçersiz JSON senaryoları ise çalıştırılmaz.

PDF oluşturma sırasında hata meydana gelirse testin yürütme sonuçları korunur ve kullanıcı bilgilendirilir.

---

## 6. Telemetri Kaydı

Kullanıcı arayüzünde telemetri kayıt özelliği bulunmaktadır.

### Kayıt oluşturma

1. Simülatöre bağlanın.
2. **Kaydı Başlat** işlemini kullanın.
3. Gelen telemetri paketlerinin kaydedilmesini bekleyin.
4. **Kaydı Durdur** işlemiyle kaydı tamamlayın.

Kayıtlar JSON Lines (`.jsonl`) formatında saklanır.

Her satır bir telemetri kaydını temsil eder ve zaman damgası, paket kimliği ve paket verisini içerir.

Kayıt işlemi asenkron bir kuyruk üzerinden yürütülür. Böylece dosya yazma işlemleri doğrudan paket alma akışını bloke etmez.

Kayıtlar uygulamanın yapılandırılmış log klasörüne kaydedilir.

---

## 7. Telemetri Log Oynatma

Daha önce oluşturulmuş JSONL dosyaları kullanıcı arayüzünde yeniden oynatılabilir.

### Oynatma adımları

1. Aktif haberleşme bağlantısını kapatın.
2. **Log Dosyası Seç** işlemiyle bir `.jsonl` dosyası seçin.
3. **Log Oynat** işlemini başlatın.
4. Telemetri verilerinin ekranda güncellenmesini takip edin.

Desteklenen kontroller:

- Oynat
- Duraklat
- Devam Et
- Durdur

Oynatma sırasında kayıtlardaki zaman damgaları kullanılarak paketler arasındaki zaman farkları korunur.

Canlı haberleşme ve log oynatma aynı anda çalıştırılmaz.

---

## 8. MATLAB Veri Aktarımı

Kaydedilmiş telemetri dosyaları MATLAB MAT-File v5 formatına dönüştürülebilir.

### Dönüştürme adımları

1. Kullanıcı arayüzündeki MATLAB dönüştürme işlemini seçin.
2. Bir JSONL telemetri dosyası belirleyin.
3. Dönüştürme işleminin tamamlanmasını bekleyin.
4. Oluşturulan `.mat` dosyasını MATLAB ortamında açın.

Dönüştürme işlemi, uygulamanın telemetri paketleri için kullandığı ortak deserileştiricilerden yararlanır.

---

## 9. Proje Yapısı

Çözüm, sorumlulukların ayrılması amacıyla birden fazla projeye bölünmüştür.

| Proje / bileşen | Sorumluluk |
|---|---|
| `Aviyonik.Simulator` | Aviyonik ünite simülatörü, telemetri üretimi, komut ve ayar işleme |
| `Aviyonik.KullaniciArayuzu` | WPF kullanıcı arayüzü, kontrol işlemleri, telemetri gösterimi |
| `Aviyonik.Haberlesme` | TCP/UDP taşıyıcıları ve haberleşme yaşam döngüsü |
| `Aviyonik.Protokol` | Paket modelleri, enum tanımları, serileştirme, ayrıştırma ve CRC doğrulama |

### Önemli kod bileşenleri

**Protokol katmanı**

- `PaketYakalayici`: Durum makinesiyle byte bazlı paket ayrıştırma
- `CRC8Hesaplayici`: CRC-8/ATM hesaplama
- Paket serileştiricileri: Binary paket oluşturma ve çözümleme

**Haberleşme katmanı**

- `IHaberlesmeTasiyici`: Ortak taşıyıcı sözleşmesi
- `TcpIstemciTasiyici`: TCP istemcisi
- `TcpSunucuTasiciyi`: TCP sunucusu
- `UdpTasiyici`: UDP haberleşmesi
- `HaberlesmeYoneticisi`: Taşıyıcı ve paket yakalayıcı koordinasyonu

**Otomasyon katmanı**

- `TestYurutucu`: Test adımlarının yürütülmesi
- `TestSenaryoOkyucusu`: JSON senaryolarının okunması
- `TestSenaryoDogrulayici`: Senaryo doğrulaması
- `TestPaketGozlemcisi`: Telemetri ve geri besleme gözlemi
- `PdfTestRaporOlusturucu`: PDF rapor oluşturma

**Loglama ve MATLAB katmanı**

- `TelemetriLogKaydedici`: JSONL kaydı
- `TelemetriLogOynatici`: Kayıt oynatma
- `TelemetriMatlabDonusturucu`: JSONL → MAT dönüşümü
- `MatFileV5Yazici`: MAT-File v5 dosya oluşturma

### Çalışma zamanı dosyaları

| Klasör / dosya              | Açıklama |
|-----------------------------|---|
| `Test/varsayilan-test.json` | Düzenlenebilir varsayılan otomasyon senaryosu |
| `Test/Raporlar/`            | Otomasyon testlerinin PDF raporları |
| `Log Kayitlari/`            | JSONL telemetri kayıtları |
| `Matlab Donusumleri/`       | Dönüştürülmüş `.mat` dosyaları |


---

## 10. Mimari ve Teknik Tercihler

### Katmanlı sorumluluk ayrımı

Haberleşme taşıyıcıları yalnızca byte aktarımından sorumludur. Paket ayrıştırma, CRC doğrulama ve iş kuralları ayrı bileşenlerde gerçekleştirilir.

### TCP ve UDP desteği

TCP akış tabanlı olduğundan paketler parçalı veya birleşik şekilde gelebilir. Paket yakalayıcı, okuma işlemleri arasında durumunu korur.

UDP datagram tabanlıdır. Datagram sonunda tamamlanmamış paketler geçersiz kabul edilir ve yakalama durumu sıfırlanır.

### CRC-8 doğrulama

CRC-8/ATM algoritması kullanılmıştır.

- Polinom: `0x07`
- Başlangıç değeri: `0x00`
- RefIn / RefOut: `false`
- XorOut: `0x00`

CRC, iki senkronizasyon byte'ı, paket kimliği, veri uzunluğu ve payload üzerinden hesaplanır.

### Asenkron çalışma

Uygulamada `async/await`, `CancellationToken`, `Channel<T>` ve `PeriodicTimer` kullanılmıştır.

Uzun süreli işlemler ve haberleşme yaşam döngüleri kontrollü şekilde sonlandırılır. UI güncellemeleri WPF Dispatcher üzerinden yapılır.

### MVVM yaklaşımı

Kullanıcı arayüzü, `CommunityToolkit.Mvvm` aracılığıyla observable property ve relay command mekanizmalarını kullanır.

### Kaynak yönetimi

Haberleşme bağlantıları ve arka plan görevleri durdurulurken iptal sinyalleri gönderilir, görevlerin tamamlanması beklenir ve ilgili kaynaklar serbest bırakılır.

---

## 11. Kullanılan Teknolojiler

- C# / .NET 8
- Windows Presentation Foundation (WPF)
- CommunityToolkit.Mvvm
- TCP / UDP Sockets
- System.Threading.Channels
- System.Text.Json
- PDFsharp / MigraDoc
- MatFileHandler

Üçüncü taraf kütüphanelerin lisans koşulları, teslim edilen paket sürümleri esas alınarak değerlendirilmelidir.

---

## 12. Notlar

- Uygulamalar Windows ortamı için geliştirilmiştir.
- Varsayılan haberleşme ayarları aynı bilgisayarda çalıştırma senaryosuna yöneliktir.
- Test otomasyonu, tanımlı uygulama kontrolleri ve haberleşme geri beslemeleri üzerinden çalışır.
- MATLAB dönüşümü, JSONL formatındaki telemetri kayıtlarını temel alır.