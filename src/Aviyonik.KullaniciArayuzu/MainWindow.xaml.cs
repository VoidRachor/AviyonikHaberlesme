using System.Windows;
using Aviyonik.KullaniciArayuzu.Viewmodels;

namespace Aviyonik.KullaniciArayuzu;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new AnaEkranModeli();
    }
}