using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace EmuLane;

public partial class MainWindow : Window
{
    readonly Profile[] _profiles =
    {
        new("Santai", "Prioritas normal, tanpa perubahan power plan. Paling aman.",
            ProcessPriorityClass.Normal, false, 0),
        new("Seimbang", "Prioritas AboveNormal dan timer 1 ms.",
            ProcessPriorityClass.AboveNormal, false, 10000),
        new("Maksimal", "AboveNormal, High Performance, timer 0,5 ms. Baterai lebih boros.",
            ProcessPriorityClass.AboveNormal, true, 5000),
    };

    Session? _session;

    public MainWindow()
    {
        InitializeComponent();
        ProfileBox.ItemsSource = _profiles;
        ProfileBox.SelectedIndex = 1;
        LoadTargets();
        Closing += (_, _) => _session?.Stop();
    }

    void LoadTargets()
    {
        var list = Tuner.FindEmulators();
        TargetBox.ItemsSource = list;
        if (list.Count > 0) TargetBox.SelectedIndex = 0;
        else Log("Emulator belum terdeteksi. Jalankan emulator lalu tekan Segarkan.");
    }

    void Log(string msg) => Dispatcher.Invoke(() =>
    {
        LogList.Items.Add($"{DateTime.Now:HH:mm:ss}  {msg}");
        LogList.ScrollIntoView(LogList.Items[^1]);
    });

    void Refresh_Click(object s, RoutedEventArgs e) => LoadTargets();

    void Profile_Changed(object s, SelectionChangedEventArgs e) =>
        ProfileDesc.Text = (ProfileBox.SelectedItem as Profile)?.Description ?? "";

    void Toggle_Click(object s, RoutedEventArgs e)
    {
        if (_session != null) { _session.Stop(); return; }

        if (TargetBox.SelectedItem is not Target t || ProfileBox.SelectedItem is not Profile p)
        {
            Log("Pilih emulator dan profil dulu.");
            return;
        }

        _session = new Session(t.Proc, p, Log);
        _session.Ended += () => Dispatcher.Invoke(() =>
        {
            _session = null;
            ToggleBtn.Content = "Mulai sesi";
            LoadTargets();
        });
        _session.Start();
        ToggleBtn.Content = "Akhiri sesi";
    }
}
