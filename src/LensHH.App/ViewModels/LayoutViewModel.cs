using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LensHH.App.Session;
using LensHH.Core.Analysis;
using LensHH.Rendering;
using Svg.Skia;

namespace LensHH.App.ViewModels;

public partial class LayoutViewModel : ObservableObject
{
    private readonly GuiSession _session;

    [ObservableProperty] private Bitmap? _layoutImage;
    [ObservableProperty] private bool _useVignettingFactors;
    [ObservableProperty] private int _numRays = 15;
    [ObservableProperty] private int _startSurface = 0;
    [ObservableProperty] private bool _startFromSurface1 = true;

    /// <summary>
    /// Wavelength dropdown items. Index 0 = "Primary" (maps to -1 passed
    /// to the engine); indices 1..N map to wavelengths 0..N-1 on the
    /// optical system.
    /// </summary>
    public ObservableCollection<string> WavelengthOptions { get; } = new();

    [ObservableProperty] private int _selectedWavelengthOption;  // 0 = Primary

    // Only a user's pick re-renders. RefreshWavelengthOptions runs on every committed cell
    // edit; clearing the items made the ComboBox write SelectedIndex = -1 back and the
    // restore set it again — up to two full layout renders per edit, Layout tab visible or not.
    partial void OnSelectedWavelengthOptionChanged(int value)
    {
        if (_refreshingOptions || value < 0) return;
        Render();
    }

    private bool _refreshingOptions;

    private bool _dirty = true;

    /// <summary>
    /// True when the most recent Render() call returned early because
    /// the system was uncomputable (missing glass, etc.). Tracked so
    /// that the next system change which transitions the system back
    /// to a computable state can trigger an automatic re-render — the
    /// user fixed their glass name in the Lens Editor and expects to
    /// see the layout reappear without having to switch tabs or hit Redraw.
    /// </summary>
    private bool _wasBlocked;

    public LayoutViewModel(GuiSession session)
    {
        _session = session;
        _session.SystemChanged += OnSystemChanged;
        RefreshWavelengthOptions();
        Render();
    }

    private void OnSystemChanged(string sender)
    {
        // Mark dirty only — the actual render happens on tab switch via
        // RenderIfDirty(), or when the user hits Redraw. Auto-rendering
        // here was causing a full ray-traced layout draw on every cell
        // edit elsewhere in the app, which made unrelated edits feel
        // sluggish even when the Layout tab wasn't visible.
        _dirty = true;
        RefreshWavelengthOptions();

        // Recovery path: if the previous Render() bailed out because
        // CannotCompute was true (e.g. missing glass on import) and the
        // user has now fixed it, render immediately so the layout
        // appears without having to switch tabs or click Redraw.
        if (_wasBlocked && !_session.CannotCompute)
            Render();
    }

    private void RefreshWavelengthOptions()
    {
        var labels = new System.Collections.Generic.List<string> { "Primary" };
        if (_session.System != null)
        {
            var sys = _session.System;
            for (int i = 0; i < sys.Wavelengths.Count; i++)
            {
                double wl = sys.Wavelengths[i].Value;
                bool isPrimary = i == sys.PrimaryWavelengthIndex;
                labels.Add($"W{i + 1}: {LabelFormat.Wavelength(wl, sys.Wavelengths)}"
                           + (isPrimary ? " (primary)" : ""));
            }
        }
        // Most edits do not touch the wavelengths: leave the list (and the ComboBox) alone.
        if (WavelengthOptions.SequenceEqual(labels)) return;

        int prior = SelectedWavelengthOption;
        _refreshingOptions = true;
        try
        {
            WavelengthOptions.Clear();
            foreach (var l in labels) WavelengthOptions.Add(l);
            // Restore prior selection if still in range; else Primary.
            SelectedWavelengthOption = prior >= 0 && prior < WavelengthOptions.Count ? prior : 0;
        }
        finally { _refreshingOptions = false; }
    }

    /// <summary>
    /// Render only if the system has changed since the last render.
    /// Called on tab switch; use Render() to force a redraw (e.g. F5).
    /// </summary>
    public void RenderIfDirty()
    {
        if (_dirty)
            Render();
    }

    [RelayCommand]
    public void Render()
    {
        if (_session.CannotCompute)
        {
            LayoutImage = null;
            _dirty = false;
            _wasBlocked = true;
            return;
        }
        _wasBlocked = false;
        try
        {
            bool fromSurf1 = StartSurface > 0 || StartFromSurface1;
            // SelectedWavelengthOption: 0 = "Primary" → pass -1 to engine
            // (engine treats -1 as "use primary"); n ≥ 1 maps to wavelength n-1.
            int wIdx = SelectedWavelengthOption <= 0 ? -1 : SelectedWavelengthOption - 1;
            var layout = SystemLayout.ComputeLayout(
                _session.AnalysisSystem, _session.GlassCatalog,
                numRays: NumRays,
                startFromSurface1: fromSurf1,
                wavelengthIndex: wIdx, useVignettingFactors: UseVignettingFactors);
            // Pass the system's field list so the renderer can show the
            // per-field summary panel (and flag fields with 0 traced rays).
            var fieldYs = _session.System.Fields.Select(f => f.Y).ToList();
            string fieldUnit = _session.System.FieldType == LensHH.Core.Enums.FieldType.ObjectHeight ? "mm" : "deg";
            string svg = SystemLayoutRenderer.Render(layout, width: 1600, height: 800,
                fieldYs: fieldYs, fieldUnit: fieldUnit);

            using var skSvg = new SKSvg();
            skSvg.FromSvg(svg);

            if (skSvg.Picture != null)
            {
                var bounds = skSvg.Picture.CullRect;
                int w = (int)bounds.Width;
                int h = (int)bounds.Height;
                if (w < 100) w = 1600;
                if (h < 100) h = 800;

                // Render at 3x for sharp display on high-DPI screens
                const int scale = 3;
                // Draw straight into an Avalonia bitmap's pixels. The old path encoded the
                // 4800x2400 raster as PNG and decoded it again — 0.3-0.6 s per render for nothing.
                LayoutImage = SkiaRaster.Render(w * scale, h * scale, canvas =>
                {
                    canvas.Clear(SkiaSharp.SKColors.White);
                    canvas.Scale(scale);
                    canvas.DrawPicture(skSvg.Picture);
                });
            }

            _dirty = false;
        }
        catch
        {
            LayoutImage = null;
        }
    }
}
