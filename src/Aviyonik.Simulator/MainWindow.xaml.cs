using System.Windows;
using Aviyonik.Simulator.ViewModels;

namespace Aviyonik.Simulator;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new SimulatorEkranModeli();
    }
}