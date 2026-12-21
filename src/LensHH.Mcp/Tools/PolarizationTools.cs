using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.ComponentModel;
using System.IO;
using System.Linq;
using LensHH.Core.IO;
using LensHH.Core.Polarization;
using ModelContextProtocol.Server;

namespace LensHH.Mcp.Tools
{
    [McpServerToolType]
    public class PolarizationTools
    {
        private readonly McpSession _session;

        public PolarizationTools(McpSession session) => _session = session;

        private const string Input =
            " input: 'unpolarized', 'x', 'y', '45', 'rcp', 'lcp', or 'Ex,Ey[,phaseX,phaseY]' (phases in degrees).";

        private const string Opts =
            " coatings=false treats every surface as bare; bulkAbsorption=false ignores the glasses' internal transmittance; " +
            "useVignettingFactors applies the fields' vignetting factors. Analysis only: the lens is never changed.";

        private const string Remember =
            " Settings left out use the ones this session remembers (polarization_settings shows them; at first: unpolarized, " +
            "coatings and bulk absorption on, vignetting factors off, grid 32, show ellipse); settings given are remembered for " +
            "later calls. The reply starts with the settings used.";

        private string? LensFolder => string.IsNullOrEmpty(_session.CurrentFilePath)
            ? null : Path.GetDirectoryName(Path.GetFullPath(_session.CurrentFilePath));

        [McpServerTool, Description("Set a surface's coating by name, for the polarization analyses. A name resolves to <name>.tfd " +
            "(a ThinFilmDesigner design) in the lens file's folder, then Documents/LensHH-LT/Coatings, then the coatings shipped " +
            "with LensHH-LT (list_coatings). IDEAL (lossless) and ABSORB (opaque) are built in. An empty name removes the coating. " +
            "reversed turns the layer order round. Leave it false for an ordinary coating on either face of a lens: the .tfd's " +
            "substrate always goes on the glass side, so a glass-to-air face is handled already. The reply says which layer faces " +
            "which medium and warns when reversed puts the substrate side towards the air.")]
        public string SetCoating(int surface, string name = "", bool reversed = false)
        {
            var sys = _session.System;
            if (surface < 1 || surface >= sys.Surfaces.Count - 1)
                return $"Error: surface must be 1..{sys.Surfaces.Count - 2}.";
            var s = sys.Surfaces[surface];
            s.Coating = name ?? "";
            s.CoatingReversed = reversed;
            if (s.Coating.Length == 0) return $"Surface {surface}: uncoated.";
            var info = CoatingInfo.Describe(sys, s, LensFolder);
            var lines = new List<string> { $"Surface {surface}: coating {info.ColumnText}." };
            if (info.IsMissing) lines.Add(info.Status + " The analyses fail until it is found.");
            else lines.Add(info.Status);
            if (info.Orientation.Length > 0) lines.Add(info.Orientation);
            if (info.Warning.Length > 0) lines.Add("Warning: " + info.Warning);
            return string.Join("\n", lines);
        }

        [McpServerTool, Description("The coatings that resolve for the current lens (built-in and .tfd files on the search folders), " +
            "the folders searched, and each surface's coating.")]
        public string ListCoatings()
        {
            var sys = _session.System;
            var lines = new System.Collections.Generic.List<string>
            {
                "Coatings found: " + string.Join(", ", CoatingLibrary.AvailableNames(LensFolder)),
                "Search folders: " + string.Join("; ", new[] { LensFolder ?? "(lens not saved)" }.Concat(CoatingLibrary.SearchFolders)),
            };
            for (int i = 1; i < sys.Surfaces.Count - 1; i++)
                if (!string.IsNullOrEmpty(sys.Surfaces[i].Coating))
                {
                    var info = CoatingInfo.Describe(sys, sys.Surfaces[i], LensFolder);
                    string extra = info.IsMissing || info.IsIgnored ? " " + info.Status
                        : info.Orientation.Length > 0 ? " " + info.Orientation : "";
                    lines.Add($"Surface {i}: {info.ColumnText}.{extra}{(info.Warning.Length > 0 ? " Warning: " + info.Warning : "")}");
                }
            return string.Join("\n", lines);
        }

        // ─── Coating file import ────────────────────────────────────────────

        [McpServerTool, Description("List the coatings in a Zemax coating file (COATING.DAT format): each layer stack (COAT) " +
            "with its layer count and whether it is in waves, and the coatings that cannot be imported (TABLE, IDEAL, " +
            "ENCRYPTED, loops, missing materials) with the reason.")]
        public string ListCoatingFile([Description("Path to the coating file (.dat).")] string path)
        {
            if (!File.Exists(path)) return $"Error: no such file: {path}";
            try
            {
                var list = CoatingFileImport.List(path);
                if (list.Count == 0) return $"{Path.GetFileName(path)} has no coatings.";
                var lines = new List<string> { $"{Path.GetFileName(path)}: {list.Count} coatings, {list.Count(e => e.CanImport)} importable." };
                foreach (var e in list)
                    lines.Add((e.CanImport ? "  " : "  (cannot import) ") + e
                              + (e.ReferenceNm is double r ? $", file says designed at {r:0.###} nm" : ""));
                return string.Join("\n", lines);
            }
            catch (Exception ex) { return $"Error: {ex.Message}"; }
        }

        [McpServerTool, Description("Import layer-stack coatings from a Zemax coating file (COATING.DAT format) as .tfd designs " +
            "in the user's coating folder (Documents/LensHH-LT/Coatings), so set_coating can then name them. Materials become " +
            "n,k tables (k made non-negative); thicknesses become physical nm. A layer in waves is converted at the wavelength " +
            "the file gives above the COAT ('designed at 550 nm'), else at referenceWavelengthNm, else at the lens's primary " +
            "wavelength. Loops are refused; tapers are ignored. The lens is not changed.")]
        public string ImportCoatingFile(
            [Description("Path to the coating file (.dat).")] string path,
            [Description("COAT names to import, comma-separated; omit or '*' for every importable one.")] string? coatings = null,
            [Description("Wavelength (nm) to count layers in waves at, when the file does not give one. Default: the lens's primary wavelength.")] double? referenceWavelengthNm = null,
            [Description("Use the wavelength the file gives above a coating, when it gives one (default true).")] bool useFileReference = true,
            [Description("Replace an existing .tfd of the same name (default false).")] bool overwrite = false)
        {
            if (!File.Exists(path)) return $"Error: no such file: {path}";
            List<CoatingFileEntry> list;
            try { list = CoatingFileImport.List(path); }
            catch (Exception ex) { return $"Error: {ex.Message}"; }

            List<string> names;
            if (string.IsNullOrWhiteSpace(coatings) || coatings.Trim() == "*")
            {
                names = list.Where(e => e.CanImport).Select(e => e.Name).ToList();
                if (names.Count == 0) return $"Error: {Path.GetFileName(path)} has no coating that can be imported.";
            }
            else names = coatings.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();

            double? refNm = referenceWavelengthNm;
            if (refNm is not > 0)
            {
                var sys = _session.System;
                refNm = sys.Wavelengths.Count > 0
                    ? sys.Wavelengths[Math.Clamp(sys.PrimaryWavelengthIndex, 0, sys.Wavelengths.Count - 1)].Value * 1000.0
                    : 550.0;
            }

            string folder = CoatingFolders.UserFolder;
            var lines = new List<string>();
            int ok = 0;
            foreach (var n in names)
            {
                var r = CoatingFileImport.Import(path, n, folder, refNm, useFileReference, overwrite: overwrite);
                if (r.Ok)
                {
                    ok++;
                    lines.Add($"Imported {r.Name}: {r.Layers} layer{(r.Layers == 1 ? "" : "s")} ({string.Join(", ", r.ThicknessNm.Select(t => t.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))} nm).");
                    lines.AddRange(r.Notes.Select(x => "  - " + x));
                }
                else lines.Add($"{n}: {r.Error}" + (r.AlreadyExists ? " (pass overwrite=true to replace it)" : ""));
            }
            lines.Insert(0, $"{ok} of {names.Count} imported to {folder}.");
            return string.Join("\n", lines);
        }

        // ─── Remembered settings ────────────────────────────────────────────

        /// <summary>
        /// Store the settings a call gives (null = not given) and return the session's settings.
        /// Everything is checked before anything is stored, so a call with a bad value changes nothing.
        /// </summary>
        private PolarizationSettings Apply(string? input, bool? coatings, bool? bulkAbsorption, bool? useVignettingFactors,
            int? transmissionGridSize = null, int? mapGridSize = null, string? show = null)
        {
            var s = _session.Polarization;
            if (string.IsNullOrWhiteSpace(input)) input = null;
            if (string.IsNullOrWhiteSpace(show)) show = null;
            if (input != null) PolarizationReport.ParseState(input);
            if (show != null) LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(show);
            if (input != null) s.SetInput(input);
            if (show != null) s.SetMapShow(show);
            if (coatings.HasValue) s.Coatings = coatings.Value;
            if (bulkAbsorption.HasValue) s.BulkAbsorption = bulkAbsorption.Value;
            if (useVignettingFactors.HasValue) s.UseVignettingFactors = useVignettingFactors.Value;
            if (transmissionGridSize.HasValue) s.SetTransmissionGridSize(transmissionGridSize.Value);
            if (mapGridSize.HasValue) s.SetMapGridSize(mapGridSize.Value);
            return s;
        }

        private PolarizationOptions Options(PolarizationSettings s) => new()
        {
            LensFolder = LensFolder,
            IncludeCoatings = s.Coatings,
            IncludeBulkAbsorption = s.BulkAbsorption,
            UseVignettingFactors = s.UseVignettingFactors,
        };

        /// <summary>Field (from 1) and wavelength (0 = primary) as 0-based indices, or an error message.</summary>
        private static string? Indices(LensHH.Core.Models.OpticalSystem sys, int field, int wavelength, out int f, out int w)
        {
            f = field - 1;
            w = wavelength <= 0 ? sys.PrimaryWavelengthIndex : wavelength - 1;
            if (f < 0 || f >= sys.Fields.Count) return $"Error: field must be 1..{sys.Fields.Count}.";
            if (w < 0 || w >= sys.Wavelengths.Count) return $"Error: wavelength must be 0 (primary) or 1..{sys.Wavelengths.Count}.";
            return null;
        }

        [McpServerTool, Description("Show, change or reset the polarization settings this session remembers: input, coatings, " +
            "bulkAbsorption, useVignettingFactors, transmissionGridSize (polarization_transmission), mapGridSize and show " +
            "(polarization_pupil_map). Any polarization tool also remembers the settings it is given, as the GUI's Polarization " +
            "window does, so they need giving only when they change. reset=true restores the defaults (unpolarized, coatings and " +
            "bulk absorption on, vignetting factors off, grids 32, show ellipse) before applying anything else given." + Input)]
        public string PolarizationSettings(string? input = null, bool? coatings = null, bool? bulkAbsorption = null,
            bool? useVignettingFactors = null, int? transmissionGridSize = null, int? mapGridSize = null, string? show = null,
            bool reset = false)
        {
            try
            {
                if (reset)
                {
                    // Check before resetting, so a bad value leaves the settings as they were.
                    if (!string.IsNullOrWhiteSpace(input)) PolarizationReport.ParseState(input);
                    if (!string.IsNullOrWhiteSpace(show)) LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(show);
                    _session.Polarization.Reset();
                }
                return Apply(input, coatings, bulkAbsorption, useVignettingFactors, transmissionGridSize, mapGridSize, show).Describe();
            }
            catch (ArgumentException e) { return $"Error: {e.Message}"; }
        }

        // ─── Analyses (text) ────────────────────────────────────────────────

        [McpServerTool, Description("Polarization ray trace of one ray (field and wavelength numbered from 1, wavelength 0 = primary; " +
            "px, py normalized pupil coordinates): per surface the angle of incidence, s and p amplitudes (flux-normalized) and " +
            "phases, Fresnel or coating T and R, internal transmittance and running transmission; then the exit field, its ellipse " +
            "and Stokes vector, the Jones matrix, diattenuation, retardance, and the 3x3 polarization ray-tracing matrix." +
            Input + Opts + Remember)]
        public string PolarizationRayTrace(int field = 1, int wavelength = 0, double px = 0, double py = 1, string? input = null,
            bool? coatings = null, bool? bulkAbsorption = null, bool? useVignettingFactors = null)
        {
            try
            {
                var sys = _session.ValidSystem;
                var err = Indices(sys, field, wavelength, out int f, out int w);
                if (err != null) return err;
                var s = Apply(input, coatings, bulkAbsorption, useVignettingFactors);
                double fx = 0.0;
                var r = PolarizationAnalysis.TraceRay(sys, _session.GlassCatalog, sys.Fields[f].Y, px, py, w,
                    PolarizationReport.ParseState(s.Input), Options(s), fx, f);
                return s.Summary() + "\n\n" + PolarizationReport.RayText(r);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException)
            {
                return $"Error: {e.Message}";
            }
        }

        [McpServerTool, Description("Polarization transmission: for every field and wavelength the transmission averaged over the pupil " +
            "for the input state, unpolarized light and X and Y linear light, then each field's chief ray surface by surface. " +
            "gridSize N samples px, py = -1 + 2i/N, i = 0..N, inside the pupil circle (default 32 = 33 x 33 points); a vignetted " +
            "ray counts 0." + Input + Opts + Remember + " savePath also writes the report to a text file.")]
        public string PolarizationTransmission(string? input = null, int? gridSize = null, bool? coatings = null,
            bool? bulkAbsorption = null, bool? useVignettingFactors = null, string? savePath = null)
        {
            try
            {
                var sys = _session.ValidSystem;
                var s = Apply(input, coatings, bulkAbsorption, useVignettingFactors, transmissionGridSize: gridSize);
                var res = PolarizationAnalysis.Transmission(sys, _session.GlassCatalog, PolarizationReport.ParseState(s.Input),
                    s.TransmissionGridSize, Options(s));
                var text = PolarizationReport.TransmissionText(res, sys);
                if (!string.IsNullOrWhiteSpace(savePath)) File.WriteAllText(savePath, text);
                return s.Summary() + "\n\n" + text;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException)
            {
                return $"Error: {e.Message}";
            }
        }

        [McpServerTool, Description("Polarization pupil map of one field and wavelength (numbered from 1; wavelength 0 = primary): " +
            "at every point of the pupil grid the 2x2 Jones matrix (launch basis to exit basis, flux-normalized, interface phases " +
            "only), diattenuation, retardance, the exit polarization ellipse and, for polarized input, the cross-polarized share. " +
            "Returns the summary (pupil-averaged transmission; mean, RMS and max diattenuation and retardance; largest ellipticity). " +
            "savePath writes the full per-point table; svgPath draws one map, show = ellipse | transmission | diattenuation | " +
            "retardance | cross | jones-amplitude | jones-phase. gridSize N gives (N+1) x (N+1) points (default 32)." +
            Input + Opts + Remember)]
        public string PolarizationPupilMap(int field = 1, int wavelength = 0, int? gridSize = null, string? input = null,
            string? show = null, string? svgPath = null, string? savePath = null,
            bool? coatings = null, bool? bulkAbsorption = null, bool? useVignettingFactors = null)
        {
            try
            {
                var sys = _session.ValidSystem;
                var err = Indices(sys, field, wavelength, out int f, out int w);
                if (err != null) return err;
                var s = Apply(input, coatings, bulkAbsorption, useVignettingFactors, mapGridSize: gridSize, show: show);
                var kind = LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(s.MapShow);
                var map = PolarizationAnalysis.PupilMap(sys, _session.GlassCatalog, f, w, PolarizationReport.ParseState(s.Input),
                    s.MapGridSize, Options(s));
                var notes = new System.Text.StringBuilder();
                if (!string.IsNullOrWhiteSpace(savePath))
                {
                    File.WriteAllText(savePath, PolarizationReport.PupilMapText(map, sys));
                    notes.AppendLine($"Written: {Path.GetFullPath(savePath)}");
                }
                if (!string.IsNullOrWhiteSpace(svgPath))
                {
                    File.WriteAllText(svgPath, LensHH.Rendering.PolarizationPupilMapRenderer.Render(map, kind,
                        $"Field {field}, wavelength {sys.Wavelengths[w].Value.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)} µm"));
                    notes.AppendLine($"Written: {Path.GetFullPath(svgPath)} ({s.MapShow})");
                }
                return s.Summary() + "\n\n" + PolarizationReport.PupilMapText(map, sys, null, includePoints: false) + notes;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException)
            {
                return $"Error: {e.Message}";
            }
        }

        // ─── Render window (RenderApp) ──────────────────────────────────────

        private Dictionary<string, object> RenderParams(PolarizationSettings s, string? savePngPath) => new()
        {
            ["Input"] = s.Input,
            ["Coatings"] = s.Coatings,
            ["BulkAbsorption"] = s.BulkAbsorption,
            ["UseVignettingFactors"] = s.UseVignettingFactors,
            ["LensFolder"] = LensFolder ?? "",
            ["SavePngPath"] = savePngPath ?? "",
        };

        /// <summary>Check the field and wavelength, apply and remember the settings, send the
        /// request, and remember it for refresh_render.</summary>
        private async Task<string> Render(string analysis, int field, int wavelength,
            Func<PolarizationSettings> apply, Action<Dictionary<string, object>, PolarizationSettings> extra,
            string what, string? savePngPath)
        {
            try
            {
                var sys = _session.ValidSystem;
                var err = Indices(sys, field, wavelength, out int f, out _);
                if (err != null) return err;
                var s = apply();
                var parms = RenderParams(s, savePngPath);
                extra(parms, s);
                parms["FieldIndex"] = f;
                parms["WavelengthIndex"] = wavelength - 1;   // -1 = primary
                try { LensHH.Core.Analysis.SemiDiameterSolver.Solve(_session.System, _session.GlassCatalog, accurateApertures: true); } catch { }
                var response = await RenderAppClient.SendAsync(_session.System, analysis, parms);
                if (!response.Success) return $"Render error: {response.Error}";
                _session.LastRenderedAnalysis = analysis;
                _session.LastRenderedParams = new Dictionary<string, object>(parms) { ["SavePngPath"] = "" };
                string shown = string.IsNullOrWhiteSpace(savePngPath)
                    ? $"{what} displayed in render window."
                    : $"{what} displayed in render window and saved to {Path.GetFullPath(savePngPath)}.";
                return shown + "\n" + s.Summary();
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException)
            {
                return $"Error: {e.Message}";
            }
        }

        [McpServerTool, Description("Show the polarization pupil map in the render window: one field and wavelength (numbered from 1; " +
            "wavelength 0 = primary). show = ellipse (the exit polarization ellipse at each point: black linear, red right-handed, " +
            "blue left-handed) | transmission | diattenuation | retardance | cross (cross-polarized share; polarized input only) | " +
            "jones-amplitude | jones-phase (the 2x2 Jones pupil). gridSize N gives (N+1) x (N+1) points. savePngPath also saves " +
            "the picture as a PNG. polarization_pupil_map returns the numbers." + Input + Opts + Remember)]
        public Task<string> RenderPolarizationPupilMap(int field = 1, int wavelength = 0, string? show = null,
            int? gridSize = null, string? input = null, bool? coatings = null, bool? bulkAbsorption = null,
            bool? useVignettingFactors = null, string? savePngPath = null)
            => Render("PolarizationPupilMap", field, wavelength,
                () => Apply(input, coatings, bulkAbsorption, useVignettingFactors, mapGridSize: gridSize, show: show),
                (p, s) => { p["Show"] = s.MapShow; p["GridSize"] = s.MapGridSize; },
                "Polarization pupil map", savePngPath);

        [McpServerTool, Description("Show the polarization transmission report in the render window: for every field and wavelength " +
            "the pupil-averaged transmission for the input state, unpolarized, X and Y light, then each field's chief ray surface " +
            "by surface. savePngPath also saves the picture as a PNG. polarization_transmission returns the same report as text." +
            Input + Opts + Remember)]
        public Task<string> RenderPolarizationTransmission(string? input = null, int? gridSize = null, bool? coatings = null,
            bool? bulkAbsorption = null, bool? useVignettingFactors = null, string? savePngPath = null)
            => Render("PolarizationTransmission", 1, 0,
                () => Apply(input, coatings, bulkAbsorption, useVignettingFactors, transmissionGridSize: gridSize),
                (p, s) => p["GridSize"] = s.TransmissionGridSize,
                "Polarization transmission", savePngPath);

        [McpServerTool, Description("Show the polarization ray trace of one ray in the render window (field and wavelength numbered " +
            "from 1, wavelength 0 = primary; px, py normalized pupil coordinates): surface by surface AOI, s and p amplitudes and " +
            "phases, T and R, then the exit ellipse, Stokes vector, Jones matrix, diattenuation, retardance and the P matrix. " +
            "savePngPath also saves the picture as a PNG. polarization_ray_trace returns the same report as text." +
            Input + Opts + Remember)]
        public Task<string> RenderPolarizationRayTrace(int field = 1, int wavelength = 0, double px = 0, double py = 1,
            string? input = null, bool? coatings = null, bool? bulkAbsorption = null, bool? useVignettingFactors = null,
            string? savePngPath = null)
            => Render("PolarizationRayTrace", field, wavelength,
                () => Apply(input, coatings, bulkAbsorption, useVignettingFactors),
                (p, s) => { p["Px"] = px; p["Py"] = py; },
                "Polarization ray trace", savePngPath);
    }
}
