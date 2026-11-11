using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KullaniciArayuzu.Otomasyon;

/// <summary>
/// JSON formatındaki otomasyon test senaryolarını asenkron olarak okuyarak TestSenaryosu nesnelerini oluşturur.
/// </summary>
public sealed class TestSenaryoOkyucusu
{
    private static readonly JsonSerializerOptions JsonSecenekler = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<TestSenaryosu> OkuAsync(string dosyaYolu, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(dosyaYolu))
        {
            throw new FileNotFoundException("Dosya bulunamadı", dosyaYolu);
        }
        
        await using var stream = File.OpenRead(dosyaYolu);
        
        var senaryo = await JsonSerializer.DeserializeAsync<TestSenaryosu>(stream, JsonSecenekler, cancellationToken);

        if (senaryo == null || senaryo.Adimlar.Count == 0)
        {
            throw new InvalidDataException("Test senaryosu geçersiz veya boş");
        }
        
        return senaryo;
    }
}