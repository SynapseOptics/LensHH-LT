using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LensHH.App.ViewModels;

namespace LensHH.App.Views;

public partial class CoatingImportDialog : Window
{
    public CoatingImportDialog()
    {
        InitializeComponent();
    }

    private CoatingImportViewModel VM => (CoatingImportViewModel)DataContext!;

    private async void Browse_Click(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Coating File",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Zemax coating file (*.dat)") { Patterns = new[] { "*.dat", "*.DAT" } },
                new FilePickerFileType("All files") { Patterns = new[] { "*" } },
            }
        });
        if (files.Count == 0) return;
        var path = files[0].TryGetLocalPath();
        if (path != null) VM.Load(path);
    }

    private void SelectAll_Click(object? sender, RoutedEventArgs e) => VM.SelectAll(true);
    private void SelectNone_Click(object? sender, RoutedEventArgs e) => VM.SelectAll(false);
    private void Import_Click(object? sender, RoutedEventArgs e) => VM.Import();
    private void Close_Click(object? sender, RoutedEventArgs e) => Close();

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(VM.DestinationFolder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = VM.DestinationFolder,
                UseShellExecute = true
            });
        }
        catch (System.Exception ex)
        {
            VM.Log = $"Could not open {VM.DestinationFolder}: {ex.Message}";
        }
    }
}
