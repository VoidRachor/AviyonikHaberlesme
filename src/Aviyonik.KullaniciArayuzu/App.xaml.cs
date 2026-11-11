using System.Configuration;
using System.Data;
using System.Windows;
using PdfSharp;
using PdfSharp.Fonts;

namespace KullaniciArayuzu;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;
        base.OnStartup(e);
    }
}