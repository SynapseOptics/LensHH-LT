using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LensHH.App.ViewModels;

namespace LensHH.App.Views;

public partial class PolarizationDialog : Window
{
    public PolarizationDialog()
    {
        InitializeComponent();
    }

    private PolarizationDialogViewModel VM => (PolarizationDialogViewModel)DataContext!;

    private async void Copy(string text)
    {
        if (!string.IsNullOrEmpty(text) && GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(text);
    }

    private async void Save(string text, string suggested)
    {
        if (string.IsNullOrEmpty(text)) return;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save report",
            SuggestedFileName = suggested,
            FileTypeChoices = new List<FilePickerFileType> { new("Text") { Patterns = new[] { "*.txt" } } },
        });
        if (file == null) return;
        await using var s = await file.OpenWriteAsync();
        s.SetLength(0);
        await using var w = new StreamWriter(s);
        await w.WriteAsync(text);
    }

    private void CopyRay_Click(object? sender, RoutedEventArgs e) => Copy(VM.RayText);
    private void SaveRay_Click(object? sender, RoutedEventArgs e) => Save(VM.RayText, "polarization-ray.txt");
    private void CopyTransmission_Click(object? sender, RoutedEventArgs e) => Copy(VM.TransmissionText);
    private void SaveTransmission_Click(object? sender, RoutedEventArgs e) => Save(VM.TransmissionText, "polarization-transmission.txt");
    private void CopyMap_Click(object? sender, RoutedEventArgs e) => Copy(VM.MapText);
    private void SaveMap_Click(object? sender, RoutedEventArgs e) => Save(VM.MapText, "polarization-pupil-map.txt");

    private async void SaveMapImage_Click(object? sender, RoutedEventArgs e)
    {
        var png = VM.MapPng();
        if (png == null) return;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save image",
            SuggestedFileName = "polarization-pupil-map.png",
            FileTypeChoices = new List<FilePickerFileType>
            {
                new("PNG image") { Patterns = new[] { "*.png" } },
                new("SVG image") { Patterns = new[] { "*.svg" } },
            },
        });
        if (file == null) return;
        await using var s = await file.OpenWriteAsync();
        s.SetLength(0);
        if (file.Name.EndsWith(".svg", System.StringComparison.OrdinalIgnoreCase))
        {
            await using var w = new StreamWriter(s);
            await w.WriteAsync(VM.MapSvg);
        }
        else await s.WriteAsync(png);
    }
}
