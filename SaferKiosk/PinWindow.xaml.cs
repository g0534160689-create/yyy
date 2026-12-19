using System.Windows;

namespace SaferKiosk;

public partial class PinWindow : Window
{
    private readonly Settings _settings;

    public PinWindow(Settings settings)
    {
        InitializeComponent();
        _settings = settings;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_settings.VerifyAdminPin(PinBox.Password))
        {
            DialogResult = true;
            return;
        }

        PinBox.Clear();
        MessageBox.Show("קוד שגוי.", "SaferKiosk", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}