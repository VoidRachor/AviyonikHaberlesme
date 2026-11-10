using System.IO;

namespace KullaniciArayuzu;

public static class DosyaYollari
{
    public static string LogKlasoru => Path.Combine(AppContext.BaseDirectory, "Log Kayitlari");
    
    public static string MatlabKlasoru => Path.Combine(AppContext.BaseDirectory, "Matlab Donusumleri");
    
    public static string TestKlasoru => Path.Combine(AppContext.BaseDirectory, "Test");
}