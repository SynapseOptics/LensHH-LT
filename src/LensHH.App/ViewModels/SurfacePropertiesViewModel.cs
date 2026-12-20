using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using LensHH.App.Session;
using LensHH.Core.Enums;
using LensHH.Core.Models;

namespace LensHH.App.ViewModels;

/// <summary>
/// Fixed/Variable/Pickup state for a single optical parameter.
/// Supports pickup with source surface, scale factor, and offset.
/// </summary>
public partial class ParameterStateViewModel : ObservableObject
{
    public string Label { get; }
    private readonly Surface _surface;
    private readonly GuiSession _session;
    private readonly PickupParameter _pickupParam;
    // 0-based generic-parameter slot; only meaningful for a SurfaceParameter pickup
    // (PRO Coordinate Break), where one surface carries several distinct params under
    // the same PickupParameter. -1 for every ordinary single-value parameter.
    private readonly int _paramIndex;
    private readonly Func<bool> _getVar;
    private readonly Action<bool> _setVar;
    private readonly bool _canVary;

    public ParameterStateViewModel(string label, Surface surface, GuiSession session,
        PickupParameter pickupParam, Func<bool> getVar, Action<bool> setVar,
        bool canVary = true, int paramIndex = -1)
    {
        Label = label;
        _surface = surface;
        _session = session;
        _pickupParam = pickupParam;
        _paramIndex = paramIndex;
        _getVar = getVar;
        _setVar = setVar;
        _canVary = canVary;

        // Find existing pickup
        var pickup = session.System.Pickups.FirstOrDefault(Matches);
        if (pickup != null)
        {
            _isPickup = true;
            _pickupSourceSurface = pickup.SourceSurfaceIndex;
            _pickupScale = pickup.ScaleFactor;
            _pickupOffset = pickup.Offset;
        }
    }

    /// <summary>Matches a pickup to THIS parameter: same target surface and parameter,
    /// and — for a slot-indexed SurfaceParameter pickup — the same slot.</summary>
    private bool Matches(Pickup p) =>
        p.TargetSurfaceIndex == _surface.Index
        && p.Parameter == _pickupParam
        && (_pickupParam != PickupParameter.SurfaceParameter || p.ParameterIndex == _paramIndex);

    [ObservableProperty] private bool _isPickup;

    public bool IsFixed
    {
        get => !_getVar() && !IsPickup;
        set
        {
            if (value) { _setVar(false); IsPickup = false; RemovePickup(); }
            OnPropertyChanged(); OnPropertyChanged(nameof(IsVariable)); OnPropertyChanged(nameof(IsPickup));
        }
    }

    /// <summary>
    /// False disables the Variable option — used for the semi-diameter / CA %
    /// on the STOP surface, whose aperture IS the system aperture and therefore
    /// can't be an optimization variable.
    /// </summary>
    public bool CanVary => _canVary;

    public bool IsVariable
    {
        get => _getVar() && !IsPickup;
        set
        {
            // Guard: the stop's aperture can't be a variable (matches the
            // optimizer's collection gate). Snap the radio back to Fixed.
            if (value && !_canVary) { OnPropertyChanged(); return; }
            if (value) { _setVar(true); IsPickup = false; RemovePickup(); }
            else _setVar(false);
            OnPropertyChanged(); OnPropertyChanged(nameof(IsFixed)); OnPropertyChanged(nameof(IsPickup));
        }
    }

    public bool IsPickupSelected
    {
        get => IsPickup;
        set
        {
            IsPickup = value;
            if (value) { _setVar(false); EnsurePickup(); }
            else RemovePickup();
            OnPropertyChanged(nameof(IsFixed)); OnPropertyChanged(nameof(IsVariable));
            OnPropertyChanged(nameof(IsPickup)); OnPropertyChanged(nameof(IsPickupSelected));
        }
    }

    private bool IsModelParam =>
        _pickupParam == PickupParameter.ModelNd
        || _pickupParam == PickupParameter.ModelVd
        || _pickupParam == PickupParameter.ModelDPgF;

    // Preceding surfaces for pickup source. Model-index pickups (Nd/Vd/dPgF) may ONLY source from
    // a preceding surface that is itself a model-glass surface — a catalog/air source has no model
    // coefficients, so picking it up would fill the target with junk (0). Filter those out so the
    // user cannot select an invalid source.
    public int[] AvailablePickupSurfaces
    {
        get
        {
            var pre = Enumerable.Range(1, Math.Max(0, _surface.Index - 1));
            if (IsModelParam)
            {
                var surfs = _session.System.Surfaces;
                pre = pre.Where(i => i < surfs.Count && surfs[i].ModelIndexEnabled);
            }
            return pre.ToArray();
        }
    }

    // Resolve a valid source-surface index, snapping the selection into the allowed set (a model
    // pickup requires a model-glass source). Returns 0 when no valid source exists.
    private int ResolvePickupSource()
    {
        int src = PickupSourceSurface > 0 ? PickupSourceSurface : 1;
        if (IsModelParam)
        {
            var avail = AvailablePickupSurfaces;
            if (avail.Length == 0) return 0;
            if (System.Array.IndexOf(avail, src) < 0) { src = avail[0]; PickupSourceSurface = src; }
        }
        return src;
    }

    [ObservableProperty] private int _pickupSourceSurface = 1;
    [ObservableProperty] private double _pickupScale = 1.0;
    [ObservableProperty] private double _pickupOffset = 0.0;

    private void EnsurePickup()
    {
        var existing = _session.System.Pickups.FirstOrDefault(Matches);
        if (existing == null)
        {
            int src = ResolvePickupSource();
            if (src <= 0) { IsPickup = false; return; }   // model pickup with no valid model source
            _session.System.Pickups.Add(new Pickup
            {
                TargetSurfaceIndex = _surface.Index,
                Parameter = _pickupParam,
                ParameterIndex = _paramIndex < 0 ? 0 : _paramIndex,
                SourceSurfaceIndex = src,
                ScaleFactor = PickupScale,
                Offset = PickupOffset
            });
        }
    }

    private void RemovePickup()
    {
        _session.System.Pickups.RemoveAll(Matches);
    }

    public void SavePickup()
    {
        if (!IsPickup) { RemovePickup(); return; }
        RemovePickup();
        int src = ResolvePickupSource();
        if (src <= 0) { IsPickup = false; return; }   // model pickup with no valid model source — revert to Fixed
        _session.System.Pickups.Add(new Pickup
        {
            TargetSurfaceIndex = _surface.Index,
            Parameter = _pickupParam,
            ParameterIndex = _paramIndex < 0 ? 0 : _paramIndex,
            SourceSurfaceIndex = src,
            ScaleFactor = PickupScale,
            Offset = PickupOffset
        });
    }
}

/// <summary>One Fringe Zernike term of a surface's departure (Zernike tab row).</summary>
public partial class ZernikeTermRow : ObservableObject
{
    private readonly Surface _surface;
    private readonly int _fringe;
    private readonly Action _onFirstTerm;

    public ZernikeTermRow(Surface surface, int fringe, Action onFirstTerm)
    {
        _surface = surface;
        _fringe = fringe;
        _onFirstTerm = onFirstTerm;
    }

    public string Label => $"Z{_fringe}";
    public string Name => ZernikeDeparture.TermName(_fringe);

    public double Value
    {
        get => _surface.Parameters[_fringe];
        set
        {
            _surface.Parameters[_fringe] = value;
            // A term needs a normalization radius to mean anything; start from the semi-diameter.
            if (value != 0 && !(_surface.Parameters[0] > 0) && _surface.SemiDiameter > 0)
                _onFirstTerm();
            OnPropertyChanged();
        }
    }

    public bool IsVariable
    {
        get => _surface.ParameterVariable[_fringe];
        set { _surface.ParameterVariable[_fringe] = value; OnPropertyChanged(); }
    }
}

/// <summary>One phase term A_i of a Binary 2 surface (Diffractive tab row).</summary>
public partial class Binary2TermRow : ObservableObject
{
    private readonly Surface _surface;
    private readonly int _term;           // 1..MaxTerms
    private readonly Action<int> _onEdited;

    public Binary2TermRow(Surface surface, int term, Action<int> onEdited)
    {
        _surface = surface;
        _term = term;
        _onEdited = onEdited;
    }

    private int Slot => Binary2Phase.CoefficientParameter(_term) - 1;   // 0-based Parameters index

    public string Label => $"A{_term}";
    public string Power => $"ρ^{2 * _term}";

    /// <summary>Invariant-culture text, so "-1.5e-3" parses on every locale.</summary>
    public string Value
    {
        get => _surface.Parameters[Slot].ToString("G10", CultureInfo.InvariantCulture);
        set
        {
            if (string.IsNullOrWhiteSpace(value)) _surface.Parameters[Slot] = 0;
            else if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                     && !double.IsNaN(v) && !double.IsInfinity(v))
                _surface.Parameters[Slot] = v;
            OnPropertyChanged();
            _onEdited(_term);
        }
    }

    public bool IsVariable
    {
        get => _surface.ParameterVariable[Slot];
        set { _surface.ParameterVariable[Slot] = value; OnPropertyChanged(); }
    }

    /// <summary>False for a term beyond N: shown dimmed, since the trace ignores it.</summary>
    public bool IsActive => _term <= Binary2Phase.TermCount(_surface);
    public double RowOpacity => IsActive ? 1.0 : 0.45;
    public void RefreshActive() { OnPropertyChanged(nameof(IsActive)); OnPropertyChanged(nameof(RowOpacity)); }
}

/// <summary>
/// ViewModel for the Surface Properties modal dialog (tabbed).
/// </summary>
public partial class SurfacePropertiesViewModel : ObservableObject
{
    private readonly Surface _surface;
    private readonly GuiSession _session;

    public int SurfaceIndex => _surface.Index;
    public string Title => $"Surface {_surface.Index} Properties";
    /// <summary>True when the surface's sag carries even-asphere terms (Even Asphere, and Binary 2,
    /// whose sag is an even asphere) — drives the Even Asphere tab's visibility.</summary>
    public bool IsEvenAsphere => _surface.HasEvenAsphereSag;
    /// <summary>True for a Binary 2 diffractive surface — drives the Diffractive tab.</summary>
    public bool IsBinary2 => _surface.Type == SurfaceType.Binary2;

    // ── Binary 2 diffractive phase  φ = M · Σ A_i (r/R)^{2i}  (Binary2Phase owns the layout) ──
    /// <summary>Diffraction order M.</summary>
    public int DiffractionOrder
    {
        get => Binary2Phase.Order(_surface);
        set
        {
            _surface.SetSetting(Binary2Phase.OrderSetting, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiffractiveFocalText));
        }
    }

    /// <summary>Number of active phase terms N (0..8). Terms beyond N are ignored by the trace.</summary>
    public int PhaseTermCount
    {
        get => Binary2Phase.TermCount(_surface);
        set
        {
            _surface.SetSetting(Binary2Phase.TermCountSetting, Math.Clamp(value, 0, Binary2Phase.MaxTerms));
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiffractiveFocalText));
            if (_binary2Terms != null) foreach (var t in _binary2Terms) t.RefreshActive();
        }
    }

    /// <summary>Normalization radius R (lens units, &gt; 0).</summary>
    public double PhaseNormRadius
    {
        get => Binary2Phase.NormRadius(_surface);
        set
        {
            if (value > 0 && !double.IsInfinity(value))
                _surface.SetParameter(Binary2Phase.NormRadiusParameter, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiffractiveFocalText));
        }
    }

    private List<Binary2TermRow>? _binary2Terms;
    /// <summary>A1..A8 (radians at r = R).</summary>
    public List<Binary2TermRow> Binary2Terms => _binary2Terms ??=
        Enumerable.Range(1, Binary2Phase.MaxTerms)
            .Select(i => new Binary2TermRow(_surface, i, OnBinary2TermEdited))
            .ToList();

    private void OnBinary2TermEdited(int term)
    {
        // Entering a non-zero term past N switches it on: the trace ignores terms beyond N, and a
        // value that silently does nothing is the worse surprise.
        if (term > PhaseTermCount && Binary2Phase.Coefficient(_surface, term) != 0)
            PhaseTermCount = term;
        OnPropertyChanged(nameof(DiffractiveFocalText));
    }

    /// <summary>The phase's own paraxial focal length at the primary wavelength (from A1 alone).</summary>
    public string DiffractiveFocalText
    {
        get
        {
            var sys = _session.System;
            int pw = sys.PrimaryWavelengthIndex;
            if (pw < 0 || pw >= sys.Wavelengths.Count) return "";
            double lambdaUm = sys.Wavelengths[pw].Value;
            double k = Binary2Phase.ParaxialPower(_surface, lambdaUm * 1e-3);
            string wl = lambdaUm.ToString("0.####", CultureInfo.InvariantCulture) + " µm";
            return k == 0
                ? $"No diffractive power at {wl} (A1 = 0 or no active terms)."
                : $"Diffractive focal length at {wl}: {(1.0 / k).ToString("G6", CultureInfo.InvariantCulture)} (from A1)";
        }
    }
    /// <summary>True for a Paraxial (ideal thin lens) surface — drives the
    /// Focal Length tab's visibility (its only shape parameter).</summary>
    public bool IsParaxial => _surface.Type == SurfaceType.Paraxial;
    /// <summary>True for a Coordinate Break (PRO) surface — drives the Coordinate Break
    /// tab's visibility. Its shape is five generic params (decenter X/Y, tilt X/Y/Z) + Order.</summary>
    public bool IsCoordinateBreak => _surface.Type == SurfaceType.CoordinateBreak;
    /// <summary>True for an ABCD ray-transfer-matrix surface (BASE — both editions) —
    /// drives the ABCD tab's visibility. Its shape is the 4 matrix params A/B/C/D.</summary>
    public bool IsAbcd => _surface.Type == SurfaceType.Abcd;

    /// <summary>True for a surface that can carry a Zernike departure (Standard, Even Asphere)
    /// — drives the Zernike tab's visibility.</summary>
    public bool CanHaveZernike => _surface.Type is SurfaceType.Standard or SurfaceType.EvenAsphere;

    /// <summary>Change of Nd of the medium after this surface (Glass Model tab).</summary>
    public double IndexOffset
    {
        get => _surface.IndexOffset;
        set { _surface.IndexOffset = value; OnPropertyChanged(); }
    }

    /// <summary>Change of Vd of the medium after this surface (Glass Model tab).</summary>
    public double AbbeOffset
    {
        get => _surface.AbbeOffset;
        set { _surface.AbbeOffset = value; OnPropertyChanged(); }
    }

    /// <summary>The departure's normalization radius (parameter 1), in lens units.</summary>
    public double ZernikeRadius
    {
        get => _surface.Parameters[0];
        set { _surface.Parameters[0] = value; OnPropertyChanged(); }
    }

    private List<ZernikeTermRow>? _zernikeTerms;
    /// <summary>Fringe Z1..Z35, each a sag in lens units.</summary>
    public List<ZernikeTermRow> ZernikeTerms => _zernikeTerms ??=
        Enumerable.Range(1, ZernikeDeparture.MaxTerms)
            .Select(j => new ZernikeTermRow(_surface, j, () => ZernikeRadius = _surface.SemiDiameter))
            .ToList();

    // Variable/Pickup tab
    public ParameterStateViewModel CurvatureState { get; }
    public ParameterStateViewModel ThicknessState { get; }
    public ParameterStateViewModel ConicState { get; }

    // Aperture solve: which quantity is the free parameter depends on the aperture mode.
    // Auto -> Clear Aperture %; Fixed -> Semi-Diameter. Only the relevant group is shown.
    public ParameterStateViewModel SemiDiameterState { get; }
    public ParameterStateViewModel ClearApertureState { get; }
    public bool IsAutoAperture  => _surface.SemiDiameterMode == SemiDiameterMode.Auto;
    public bool IsFixedAperture => _surface.SemiDiameterMode == SemiDiameterMode.Fixed;

    // Glass Model tab — when enabled the refractive index is computed from the
    // three model-glass parameters (Nd/Vd/dPgF) instead of a catalog material.
    // Each parameter can be Fixed / Variable / Pickup like curvature or thickness.
    public ParameterStateViewModel ModelNdState { get; }
    public ParameterStateViewModel ModelVdState { get; }
    public ParameterStateViewModel ModelDPgFState { get; }

    // Paraxial (ideal thin lens) focal length — the surface's single shape
    // parameter, Fixed / Variable / Pickup like any other.
    public ParameterStateViewModel FocalLengthState { get; }

    // Coordinate Break (PRO): five generic params, each Fixed / Variable / Pickup.
    // Slots 0..4 = Decenter X, Decenter Y, Tilt X, Tilt Y, Tilt Z (0-based storage;
    // "Parameter 1..5" to the user). Order lives in Settings[0].
    // Nullable: CB and ABCD BOTH alias Surface.ParameterVariable[0..3], so only the set matching
    // this surface's type is constructed (see the ctor). The other stays null; its (hidden) tab's
    // bindings resolve to null harmlessly. This prevents the shared-slot clobber that silently
    // reverted a just-set ABCD variable to Fixed.
    public ParameterStateViewModel? DecenterXState { get; }
    public ParameterStateViewModel? DecenterYState { get; }
    public ParameterStateViewModel? TiltXState { get; }
    public ParameterStateViewModel? TiltYState { get; }
    public ParameterStateViewModel? TiltZState { get; }

    // ABCD (base): four matrix params, each Fixed / Variable / Pickup.
    // Slots 0..3 = A, B, C, D ("Parameter 1..4" to the user).
    public ParameterStateViewModel? AState { get; }
    public ParameterStateViewModel? BState { get; }
    public ParameterStateViewModel? CState { get; }
    public ParameterStateViewModel? DState { get; }

    /// <summary>
    /// Enable/disable model-glass mode. Toggling is where Glass ⇄ Model
    /// conversion happens (per the design): enabling loads Nd/Vd/dPgF from the
    /// currently-specified catalog glass; disabling finds the closest catalog
    /// glass to the (possibly optimizer-modified) model parameters and writes
    /// it back to the Material column.
    /// </summary>
    public bool ModelIndexEnabled
    {
        get => _surface.ModelIndexEnabled;
        set
        {
            if (_surface.ModelIndexEnabled == value) return;

            // Preferred catalogs drive both the extract and the closest-match
            // search; an empty list means "search all loaded catalogs".
            var preferred = _session.System.GlassCatalogs != null && _session.System.GlassCatalogs.Count > 0
                ? _session.System.GlassCatalogs
                : null;

            if (value)
            {
                // Glass -> Model: seed the three parameters from the current glass.
                var p = _session.GlassCatalog.ExtractModelParams(_surface.Material, preferred);
                if (p.HasValue)
                {
                    _surface.ModelNd = p.Value.Nd;
                    _surface.ModelVd = p.Value.Vd;
                    _surface.ModelDPgF = p.Value.DPgF;
                }
                _surface.ModelIndexEnabled = true;
            }
            else
            {
                // Model -> Glass: snap to the closest real catalog glass.
                // FindClosestGlass returns a "CATALOG:GLASS" key; Material stores
                // the bare glass name, so strip the catalog prefix.
                var g = _session.GlassCatalog.FindClosestGlass(
                    _surface.ModelNd, _surface.ModelVd, _surface.ModelDPgF, preferred);
                if (!string.IsNullOrEmpty(g))
                {
                    int ci = g.IndexOf(':');
                    _surface.Material = ci >= 0 ? g.Substring(ci + 1) : g;
                }
                _surface.ModelIndexEnabled = false;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(ModelNdValue));
            OnPropertyChanged(nameof(ModelVdValue));
            OnPropertyChanged(nameof(ModelDPgFValue));
            OnPropertyChanged(nameof(GlassDisplay));
        }
    }

    public double ModelNdValue
    {
        get => _surface.ModelNd;
        set { _surface.ModelNd = value; OnPropertyChanged(); }
    }

    public double ModelVdValue
    {
        get => _surface.ModelVd;
        set { _surface.ModelVd = value; OnPropertyChanged(); }
    }

    public double ModelDPgFValue
    {
        get => _surface.ModelDPgF;
        set { _surface.ModelDPgF = value; OnPropertyChanged(); }
    }

    /// <summary>Paraxial focal length f (mm). PositiveInfinity = zero power.</summary>
    public double FocalLengthValue
    {
        get => _surface.FocalLength;
        set { _surface.FocalLength = value; OnPropertyChanged(); OnPropertyChanged(nameof(FocalPowerText)); }
    }

    // ── Coordinate Break parameters (mm / degrees). Stored 0-based in Surface.Parameters;
    //    exposed here as named values. Order is Settings[0] (0 = decenter then tilt,
    //    the ZEMAX default; 1 = tilt then decenter). ─────────────────────────────────────
    public double DecenterXValue { get => _surface.Parameters[0]; set { _surface.Parameters[0] = value; OnPropertyChanged(); } }
    public double DecenterYValue { get => _surface.Parameters[1]; set { _surface.Parameters[1] = value; OnPropertyChanged(); } }
    public double TiltXValue     { get => _surface.Parameters[2]; set { _surface.Parameters[2] = value; OnPropertyChanged(); } }
    public double TiltYValue     { get => _surface.Parameters[3]; set { _surface.Parameters[3] = value; OnPropertyChanged(); } }
    public double TiltZValue     { get => _surface.Parameters[4]; set { _surface.Parameters[4] = value; OnPropertyChanged(); } }

    /// <summary>Coordinate Break Order: 0 = decenter then tilt (ZEMAX default), 1 = tilt
    /// then decenter. Bound to a two-item ComboBox (SelectedIndex).</summary>
    public int OrderIndex
    {
        get => _surface.Settings[0] == 1 ? 1 : 0;
        set { _surface.Settings[0] = value == 1 ? 1 : 0; OnPropertyChanged(); }
    }

    // ── ABCD ray-transfer-matrix params (dimensionless). Stored 0-based in
    //    Surface.Parameters[0..3] = A,B,C,D; the matrix acts on ray height + slope. ────
    public double AValue { get => _surface.Parameters[0]; set { _surface.Parameters[0] = value; OnPropertyChanged(); } }
    public double BValue { get => _surface.Parameters[1]; set { _surface.Parameters[1] = value; OnPropertyChanged(); } }
    public double CValue { get => _surface.Parameters[2]; set { _surface.Parameters[2] = value; OnPropertyChanged(); } }
    public double DValue { get => _surface.Parameters[3]; set { _surface.Parameters[3] = value; OnPropertyChanged(); } }

    /// <summary>Read-only optical power in diopters — the quantity the optimizer
    /// varies (set its min/max in the Variable Editor). 0 D = afocal.</summary>
    public string FocalPowerText => double.IsInfinity(_surface.FocalLength)
        ? "0 D (afocal)"
        : _surface.FocalPower.ToString("G6", CultureInfo.InvariantCulture) + " D";

    /// <summary>What the read-only "Glass" reference field shows on the tab:
    /// "Model" while model-index is enabled, otherwise the catalog material.</summary>
    public string GlassDisplay =>
        _surface.ModelIndexEnabled ? "Model" : (_surface.Material ?? string.Empty);

    public double SemiDiameterValue
    {
        get => _surface.SemiDiameter;
        set { _surface.SemiDiameter = value; OnPropertyChanged(); }
    }

    public double ClearAperturePercentValue
    {
        get => _surface.ClearAperturePercent;
        set { _surface.ClearAperturePercent = value; OnPropertyChanged(); }
    }

    public double Curvature
    {
        get => _surface.Curvature;
        set { _surface.Curvature = value; OnPropertyChanged(); }
    }

    public double Thickness
    {
        get => _surface.Thickness;
        set { _surface.Thickness = value; OnPropertyChanged(); }
    }

    public double Conic
    {
        get => _surface.Conic;
        set { _surface.Conic = value; OnPropertyChanged(); }
    }

    // Aperture tab
    // ── Coating (polarization analysis only) ──────────────────────────────────────────────
    private string? LensFolder => string.IsNullOrEmpty(_session.FilePath) ? null : System.IO.Path.GetDirectoryName(_session.FilePath);

    /// <summary>The drop-down entry that means "no coating".</summary>
    public const string NoCoatingChoice = "(none)";

    private List<string>? _coatingChoices;

    /// <summary>The coating drop-down: (none), IDEAL, ABSORB, every .tfd on the search folders,
    /// and, if the surface names a coating that is not found, that name too, so it is not lost.</summary>
    public List<string> CoatingChoices => _coatingChoices ??= BuildCoatingChoices();

    private List<string> BuildCoatingChoices()
    {
        var list = new List<string> { NoCoatingChoice };
        list.AddRange(LensHH.Core.Polarization.CoatingLibrary.AvailableNames(LensFolder));
        var current = _surface.Coating?.Trim();
        if (!string.IsNullOrEmpty(current) && !list.Any(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase)))
            list.Add(current!);
        return list;
    }

    /// <summary>The drop-down selection, matched to the surface's coating name without regard to case.</summary>
    public string SelectedCoatingChoice
    {
        get
        {
            var name = _surface.Coating?.Trim();
            if (string.IsNullOrEmpty(name)) return NoCoatingChoice;
            return CoatingChoices.FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) ?? name!;
        }
        set
        {
            // A ComboBox sets null while its item list is being replaced: ignore that.
            if (value == null) return;
            Coating = value == NoCoatingChoice ? string.Empty : value;
            OnPropertyChanged();
        }
    }

    /// <summary>Re-read the coating folders, for a .tfd added while the dialog is open.</summary>
    public void RefreshCoatings()
    {
        _coatingChoices = null;
        OnPropertyChanged(nameof(CoatingChoices));
        OnPropertyChanged(nameof(SelectedCoatingChoice));
        OnPropertyChanged(nameof(CoatingStatus));
    }

    /// <summary>The user's coating folder (Documents\LensHH-LT\Coatings), created if missing.</summary>
    public string UserCoatingFolder
    {
        get
        {
            var f = LensHH.Core.IO.CoatingFolders.UserFolder;
            try { System.IO.Directory.CreateDirectory(f); } catch (Exception) { }
            return f;
        }
    }

    public string Coating
    {
        get => _surface.Coating;
        set
        {
            _surface.Coating = value ?? string.Empty;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CoatingStatus));
        }
    }

    public bool CoatingReversed
    {
        get => _surface.CoatingReversed;
        set { _surface.CoatingReversed = value; OnPropertyChanged(); }
    }

    /// <summary>Where the coating name resolves, or why it does not.</summary>
    public string CoatingStatus
    {
        get
        {
            var name = _surface.Coating;
            if (string.IsNullOrWhiteSpace(name)) return "Uncoated: bare Fresnel interface.";
            if (LensHH.Core.Polarization.CoatingLibrary.IsBuiltIn(name))
                return name.Trim().ToUpperInvariant() == "IDEAL"
                    ? "IDEAL: every ray passes (or, on a mirror, reflects) with no loss and no phase change."
                    : "ABSORB: every ray is stopped.";
            var file = LensHH.Core.Polarization.CoatingLibrary.FindFile(name, LensFolder);
            if (file == null)
                return $"Not found: {name}.tfd is not in the lens folder, {LensHH.Core.IO.CoatingFolders.UserFolder}, or the coatings shipped with LensHH-LT.";
            try
            {
                var c = LensHH.Core.Polarization.CoatingLibrary.Resolve(name, LensFolder);
                return $"{c.Layers.Count} layer(s), from {file}";
            }
            catch (Exception ex) { return $"Cannot read {file}: {ex.Message}"; }
        }
    }

    public string CoatingFolderHint =>
        $"A coating is a ThinFilmDesigner design, <name>.tfd. LensHH-LT looks for it in the lens file's folder, then {LensHH.Core.IO.CoatingFolders.UserFolder}, then the coatings shipped with LensHH-LT. Coatings are used only by the Polarization analyses.";

    public double InnerRadius
    {
        get => _surface.InnerRadius;
        set { _surface.InnerRadius = value; OnPropertyChanged(); }
    }

    public double ObscurationRadius
    {
        get => _surface.ObscurationRadius;
        set { _surface.ObscurationRadius = value; OnPropertyChanged(); }
    }

    // Even Asphere tab — bound as strings with explicit invariant-culture
    // parsing so values like "1e-6" / "1.5E-12" are always accepted
    // regardless of the user's regional decimal separator. The previous
    // direct double bindings went through Avalonia's culture-aware
    // converter, which rejected scientific notation on some locales —
    // very cumbersome for aspheric coefficients that span 1e-6 to 1e-15.
    private string FormatCoeff(double v) =>
        v.ToString("G8", CultureInfo.InvariantCulture);

    private void SetCoeff(int index, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            _surface.AsphericCoefficients[index] = 0;
            return;
        }
        if (double.TryParse(text, NumberStyles.Float | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture, out double v))
        {
            _surface.AsphericCoefficients[index] = v;
        }
        // Silently ignore unparseable input (TextBox keeps its prior value
        // until the user types something valid).
    }

    public string A2  { get => FormatCoeff(_surface.AsphericCoefficients[0]); set { SetCoeff(0, value); OnPropertyChanged(); } }
    public string A4  { get => FormatCoeff(_surface.AsphericCoefficients[1]); set { SetCoeff(1, value); OnPropertyChanged(); } }
    public string A6  { get => FormatCoeff(_surface.AsphericCoefficients[2]); set { SetCoeff(2, value); OnPropertyChanged(); } }
    public string A8  { get => FormatCoeff(_surface.AsphericCoefficients[3]); set { SetCoeff(3, value); OnPropertyChanged(); } }
    public string A10 { get => FormatCoeff(_surface.AsphericCoefficients[4]); set { SetCoeff(4, value); OnPropertyChanged(); } }
    public string A12 { get => FormatCoeff(_surface.AsphericCoefficients[5]); set { SetCoeff(5, value); OnPropertyChanged(); } }
    public string A14 { get => FormatCoeff(_surface.AsphericCoefficients[6]); set { SetCoeff(6, value); OnPropertyChanged(); } }
    public string A16 { get => FormatCoeff(_surface.AsphericCoefficients[7]); set { SetCoeff(7, value); OnPropertyChanged(); } }

    public bool A2Var { get => _surface.AsphericVariable[0]; set { _surface.AsphericVariable[0] = value; OnPropertyChanged(); } }
    public bool A4Var { get => _surface.AsphericVariable[1]; set { _surface.AsphericVariable[1] = value; OnPropertyChanged(); } }
    public bool A6Var { get => _surface.AsphericVariable[2]; set { _surface.AsphericVariable[2] = value; OnPropertyChanged(); } }
    public bool A8Var { get => _surface.AsphericVariable[3]; set { _surface.AsphericVariable[3] = value; OnPropertyChanged(); } }
    public bool A10Var { get => _surface.AsphericVariable[4]; set { _surface.AsphericVariable[4] = value; OnPropertyChanged(); } }
    public bool A12Var { get => _surface.AsphericVariable[5]; set { _surface.AsphericVariable[5] = value; OnPropertyChanged(); } }
    public bool A14Var { get => _surface.AsphericVariable[6]; set { _surface.AsphericVariable[6] = value; OnPropertyChanged(); } }
    public bool A16Var { get => _surface.AsphericVariable[7]; set { _surface.AsphericVariable[7] = value; OnPropertyChanged(); } }

    public SurfacePropertiesViewModel(Surface surface, GuiSession session)
    {
        _surface = surface;
        _session = session;

        CurvatureState = new ParameterStateViewModel("Curvature", surface, session,
            PickupParameter.Radius, () => surface.CurvatureVariable, v => surface.CurvatureVariable = v);
        ThicknessState = new ParameterStateViewModel("Thickness", surface, session,
            PickupParameter.Thickness, () => surface.ThicknessVariable, v => surface.ThicknessVariable = v);
        ConicState = new ParameterStateViewModel("Conic", surface, session,
            PickupParameter.Conic, () => surface.ConicVariable, v => surface.ConicVariable = v);

        // The stop surface's aperture IS the system aperture (EPD/F#/NA), so its
        // semi-diameter and CA % can never be optimization variables — disable that option.
        SemiDiameterState = new ParameterStateViewModel("Semi-Diameter", surface, session,
            PickupParameter.SemiDiameter, () => surface.SemiDiameterVariable, v => surface.SemiDiameterVariable = v,
            canVary: !surface.IsStop);
        ClearApertureState = new ParameterStateViewModel("Clear Aperture %", surface, session,
            PickupParameter.ClearAperturePercent, () => surface.ClearAperturePercentVariable, v => surface.ClearAperturePercentVariable = v,
            canVary: !surface.IsStop);

        ModelNdState = new ParameterStateViewModel("Model Nd", surface, session,
            PickupParameter.ModelNd, () => surface.ModelNdVariable, v => surface.ModelNdVariable = v);
        ModelVdState = new ParameterStateViewModel("Model Vd", surface, session,
            PickupParameter.ModelVd, () => surface.ModelVdVariable, v => surface.ModelVdVariable = v);
        ModelDPgFState = new ParameterStateViewModel("Model dPgF", surface, session,
            PickupParameter.ModelDPgF, () => surface.ModelDPgFVariable, v => surface.ModelDPgFVariable = v);

        FocalLengthState = new ParameterStateViewModel("Focal Length", surface, session,
            PickupParameter.FocalLength, () => surface.FocalLengthVariable, v => surface.FocalLengthVariable = v);

        // Coordinate Break params (slots 0..4) and ABCD params (slots 0..3) BOTH alias the SAME
        // generic Surface.ParameterVariable[]/Parameters[] slots — DecenterX and A both own slot 0,
        // DecenterY and B slot 1, etc. A surface is EXACTLY ONE of these types, so construct ONLY the
        // matching set. Constructing both left the OTHER type's state VM aliasing the same slots; on a
        // hidden/collapsed tab its "Fixed" radio still bound and could write ParameterVariable[slot] =
        // false through the shared setter — silently reverting the ABCD variable the user just set
        // (the "ABCD variables won't stick / revert to Fixed" bug). Apply() already guarded the twin
        // hazard for pickups; this closes it for the variable flag at the source.
        if (IsCoordinateBreak)
        {
            DecenterXState = new ParameterStateViewModel("Decenter X", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[0], v => surface.ParameterVariable[0] = v, paramIndex: 0);
            DecenterYState = new ParameterStateViewModel("Decenter Y", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[1], v => surface.ParameterVariable[1] = v, paramIndex: 1);
            TiltXState = new ParameterStateViewModel("Tilt X", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[2], v => surface.ParameterVariable[2] = v, paramIndex: 2);
            TiltYState = new ParameterStateViewModel("Tilt Y", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[3], v => surface.ParameterVariable[3] = v, paramIndex: 3);
            TiltZState = new ParameterStateViewModel("Tilt Z", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[4], v => surface.ParameterVariable[4] = v, paramIndex: 4);
        }
        else if (IsAbcd)
        {
            AState = new ParameterStateViewModel("A", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[0], v => surface.ParameterVariable[0] = v, paramIndex: 0);
            BState = new ParameterStateViewModel("B", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[1], v => surface.ParameterVariable[1] = v, paramIndex: 1);
            CState = new ParameterStateViewModel("C", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[2], v => surface.ParameterVariable[2] = v, paramIndex: 2);
            DState = new ParameterStateViewModel("D", surface, session,
                PickupParameter.SurfaceParameter, () => surface.ParameterVariable[3], v => surface.ParameterVariable[3] = v, paramIndex: 3);
        }
    }

    public void Apply()
    {
        CurvatureState.SavePickup();
        ThicknessState.SavePickup();
        ConicState.SavePickup();
        SemiDiameterState.SavePickup();
        ClearApertureState.SavePickup();
        ModelNdState.SavePickup();
        ModelVdState.SavePickup();
        ModelDPgFState.SavePickup();
        FocalLengthState.SavePickup();
        // Coordinate Break and ABCD both key their generic SurfaceParameter pickups on
        // Parameters slots (CB 0..4, ABCD 0..3), so save only the set that matches this
        // surface's type — otherwise the OTHER type's states (IsPickup=false) would remove
        // this type's slot pickups. A surface is exactly one of these types.
        if (IsCoordinateBreak)
        {
            DecenterXState?.SavePickup();
            DecenterYState?.SavePickup();
            TiltXState?.SavePickup();
            TiltYState?.SavePickup();
            TiltZState?.SavePickup();
        }
        else if (IsAbcd)
        {
            AState?.SavePickup();
            BState?.SavePickup();
            CState?.SavePickup();
            DState?.SavePickup();
        }
        _session.NotifySystemChanged("properties");
    }
}
