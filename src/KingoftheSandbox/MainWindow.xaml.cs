using System.IO;
using System.Windows;
using KingoftheSandbox.ViewModels;

namespace KingoftheSandbox;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        // If launched with a .wsb file path argument, load it automatically
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && File.Exists(args[1]))
        {
            _viewModel.LoadWsbFromPath(args[1]);
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
            if (files is { Length: > 0 } &&
                (files[0].EndsWith(".wsb", StringComparison.OrdinalIgnoreCase) ||
                 files[0].EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
                return;
            }
        }

        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
        if (files is { Length: > 0 } && File.Exists(files[0]))
        {
            _viewModel.LoadWsbFromPath(files[0]);
        }
    }
}