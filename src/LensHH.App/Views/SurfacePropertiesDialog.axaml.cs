using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LensHH.App.ViewModels;

namespace LensHH.App.Views;

public partial class SurfacePropertiesDialog : Window
{
    public SurfacePropertiesDialog()
    {
        InitializeComponent();
        AddHandler(GotFocusEvent, (_, e) =>
        {
            if (e.Source is TextBox tb && tb.FindAncestorOfType<DataGrid>() != null)
                Dispatcher.UIThread.Post(() => tb.SelectAll());
        }, RoutingStrategies.Bubble);
    }

    private void OK_Click(object? sender, RoutedEventArgs e)
    {
        (DataContext as SurfacePropertiesViewModel)?.Apply();
        Close();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e) => Close();

    private void RefreshCoatings_Click(object? sender, RoutedEventArgs e) =>
        (DataContext as SurfacePropertiesViewModel)?.RefreshCoatings();

    private async void ImportCoatingFile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SurfacePropertiesViewModel vm) return;
        var import = new CoatingImportViewModel(vm.Session);
        await new CoatingImportDialog { DataContext = import }.ShowDialog(this);
        if (import.ImportedCount > 0) vm.RefreshCoatings();
    }

    private void OpenCoatingFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SurfacePropertiesViewModel vm) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = vm.UserCoatingFolder,
                UseShellExecute = true
            });
        }
        catch (System.Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Open coating folder failed: {ex.Message}");
        }
    }
}
