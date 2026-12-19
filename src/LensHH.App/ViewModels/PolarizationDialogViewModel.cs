using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LensHH.App.Session;
using LensHH.Core.IO;
using LensHH.Core.Polarization;
using LensHH.Rendering;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Svg.Skia;

namespace LensHH.App.ViewModels;

/// <summary>
/// Polarization menu: one ray traced with its polarization state surface by surface, and the
/// pupil-averaged transmission of every field and wavelength. Analysis only: the lens never changes.
/// </summary>
public partial class PolarizationDialogViewModel : ObservableObject
{
    private readonly GuiSession _session;

    public static readonly string[] StateNames =
    {
        "Unpolarized", "Linear X", "Linear Y", "Linear 45°", "Right circular", "Left circular", "Custom (Ex, Ey, phases)",
    };

    public string[] States => StateNames;
    public ObservableCollection<string> FieldOptions { get; } = new();
    public ObservableCollection<string> WaveOptions { get; } = new();
    public int[] GridSizes { get; } = { 8, 16, 32, 64, 128 };

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsCustom))] private int _selectedState;
    [ObservableProperty] private double _ex = 1.0;
    [ObservableProperty] private double _ey;
    [ObservableProperty] private double _phaseX;
    [ObservableProperty] private double _phaseY;
    public bool IsCustom => SelectedState == StateNames.Length - 1;

    [ObservableProperty] private int _selectedFieldIndex;
    [ObservableProperty] private int _selectedWaveIndex;
    [ObservableProperty] private double _px;
    [ObservableProperty] private double _py = 1.0;
    [ObservableProperty] private int _gridSize = 32;
    [ObservableProperty] private bool _includeCoatings = true;
    [ObservableProperty] private bool _includeBulkAbsorption = true;
    [ObservableProperty] private bool _useVignettingFactors;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _rayText = "";
    [ObservableProperty] private string _transmissionText = "";

    public PolarizationDialogViewModel(GuiSession session)
    {
        _session = session;
        var system = _session.AnalysisSystem;
        for (int i = 0; i < system.Fields.Count; i++)
        {
            string unit = system.FieldType == Core.Enums.FieldType.ObjectAngle ? "°" : " mm";
            FieldOptions.Add($"{i + 1}: {LabelFormat.FieldValue(system.Fields[i].Y, system.Fields)}{unit}");
        }
        for (int i = 0; i < system.Wavelengths.Count; i++)
            WaveOptions.Add($"{i + 1}: {system.Wavelengths[i].Value.ToString("F4", CultureInfo.InvariantCulture)} µm"
                            + (i == system.PrimaryWavelengthIndex ? " (primary)" : ""));
        SelectedWaveIndex = Math.Max(0, system.PrimaryWavelengthIndex);
        int coated = 0;
        foreach (var s in system.Surfaces) if (!string.IsNullOrWhiteSpace(s.Coating)) coated++;
        StatusText = coated == 0
            ? "No surface has a coating: every interface is bare (Fresnel). Set coatings on the Coating tab of Surface Properties."
            : $"{coated} coated surface(s).";
    }

    private PolarizationState Input() => SelectedState switch
    {
        0 => PolarizationState.UnpolarizedLight,
        1 => PolarizationState.LinearX,
        2 => PolarizationState.LinearY,
        3 => PolarizationState.Linear45,
        4 => PolarizationState.RightCircular,
        5 => PolarizationState.LeftCircular,
        _ => Ex == 0 && Ey == 0
            ? throw new ArgumentException("Ex and Ey cannot both be 0.")
            : new PolarizationState { Ex = Ex, Ey = Ey, PhaseXDeg = PhaseX, PhaseYDeg = PhaseY },
    };

    private PolarizationOptions Options() => new()
    {
        LensFolder = string.IsNullOrEmpty(_session.FilePath) ? null : Path.GetDirectoryName(_session.FilePath),
        IncludeCoatings = IncludeCoatings,
        IncludeBulkAbsorption = IncludeBulkAbsorption,
        UseVignettingFactors = UseVignettingFactors,
    };

    [RelayCommand]
    private async Task TraceRayAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "Tracing…";
        try
        {
            var system = _session.AnalysisSystem;
            var glass = _session.GlassCatalog;
            var input = Input();
            var opt = Options();
            int f = Math.Clamp(SelectedFieldIndex, 0, system.Fields.Count - 1);
            int w = Math.Clamp(SelectedWaveIndex, 0, system.Wavelengths.Count - 1);
            double px = Px, py = Py;
            var text = await Task.Run(() =>
            {
                double fx = 0.0;
                var r = PolarizationAnalysis.TraceRay(system, glass, system.Fields[f].Y, px, py, w, input, opt, fx, f);
                return PolarizationReport.RayText(r);
            });
            RayText = text;
            StatusText = "Done.";
        }
        catch (Exception ex) { StatusText = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task TransmissionAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "Computing transmission…";
        try
        {
            var system = _session.AnalysisSystem;
            var glass = _session.GlassCatalog;
            var input = Input();
            var opt = Options();
            int grid = GridSize;
            var text = await Task.Run(() =>
                PolarizationReport.TransmissionText(PolarizationAnalysis.Transmission(system, glass, input, grid, opt), system));
            TransmissionText = text;
            StatusText = "Done.";
        }
        catch (Exception ex) { StatusText = ex.Message; }
        finally { IsBusy = false; }
    }
    // ── Pupil map ──────────────────────────────────────────────────────────

    public string[] MapKinds => PolarizationPupilMapRenderer.KindNames;
    [ObservableProperty] private int _mapKindIndex;
    [ObservableProperty] private int _mapGridSize = 32;
    [ObservableProperty] private Bitmap? _mapImage;
    [ObservableProperty] private string _mapText = "";
    private PolarizationPupilMap? _lastMap;
    private string _lastMapTitle = "";

    /// <summary>The SVG of the map on show, for Save image.</summary>
    public string? MapSvg { get; private set; }

    partial void OnMapKindIndexChanged(int value) => RenderMap();

    private void RenderMap()
    {
        if (_lastMap == null) { MapImage = null; MapSvg = null; return; }
        var kind = (PolarizationMapKind)Math.Clamp(MapKindIndex, 0, MapKinds.Length - 1);
        MapSvg = PolarizationPupilMapRenderer.Render(_lastMap, kind, _lastMapTitle);
        MapImage = ToBitmap(MapSvg);
    }

    private static Bitmap? ToBitmap(string svg)
    {
        var png = SvgToPng(svg);
        if (png == null) return null;
        using var ms = new MemoryStream(png);
        return new Bitmap(ms);
    }

    /// <summary>The map on show as PNG bytes (twice the SVG's size).</summary>
    public byte[]? MapPng() => MapSvg == null ? null : SvgToPng(MapSvg);

    private static byte[]? SvgToPng(string svg)
    {
        using var sk = new SKSvg();
        sk.FromSvg(svg);
        if (sk.Picture == null) return null;
        var b = sk.Picture.CullRect;
        using var bmp = new SKBitmap((int)Math.Ceiling(b.Width * 2), (int)Math.Ceiling(b.Height * 2));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);
        canvas.Scale(2f);
        canvas.DrawPicture(sk.Picture);
        using var image = SKImage.FromBitmap(bmp);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [RelayCommand]
    private async Task PupilMapAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "Computing the pupil map…";
        try
        {
            var system = _session.AnalysisSystem;
            var glass = _session.GlassCatalog;
            var input = Input();
            var opt = Options();
            int f = Math.Clamp(SelectedFieldIndex, 0, system.Fields.Count - 1);
            int w = Math.Clamp(SelectedWaveIndex, 0, system.Wavelengths.Count - 1);
            int grid = MapGridSize;
            var (map, text) = await Task.Run(() =>
            {
                var m = PolarizationAnalysis.PupilMap(system, glass, f, w, input, grid, opt);
                return (m, PolarizationReport.PupilMapText(m, system));
            });
            _lastMap = map;
            _lastMapTitle = $"Field {FieldOptions[f]}, wavelength {WaveOptions[w]}";
            MapText = text;
            RenderMap();
            StatusText = string.Format(CultureInfo.InvariantCulture,
                "Done: {0} of {1} rays passed; pupil-averaged transmission {2:F5}.", map.RaysPassed, map.RaysInPupil, map.Transmission);
        }
        catch (Exception ex) { StatusText = ex.Message; }
        finally { IsBusy = false; }
    }
}
