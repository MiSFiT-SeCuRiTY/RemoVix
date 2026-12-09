using System.Windows;
using RemoVix.Services;
using RemoVix.ViewModels;

namespace RemoVix.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                await vm.RefreshAsync();
        };
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        // Settings window will be added in the next step.
        MessageBox.Show("Settings window coming next.", "RemoVix");
    }
}