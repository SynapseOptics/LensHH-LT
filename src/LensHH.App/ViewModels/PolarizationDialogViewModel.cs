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
}
