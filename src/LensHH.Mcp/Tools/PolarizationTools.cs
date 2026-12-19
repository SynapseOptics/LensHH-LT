using System;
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
            " input: 'unpolarized' (default), 'x', 'y', '45', 'rcp', 'lcp', or 'Ex,Ey[,phaseX,phaseY]' (phases in degrees).";

        private const string Opts =
            " coatings=false treats every surface as bare; bulkAbsorption=false ignores the glasses' internal transmittance; " +
            "useVignettingFactors applies the fields' vignetting factors. Analysis only: the lens is never changed.";

        private string? LensFolder => string.IsNullOrEmpty(_session.CurrentFilePath)
            ? null : Path.GetDirectoryName(Path.GetFullPath(_session.CurrentFilePath));

        private PolarizationOptions Options(bool coatings, bool bulkAbsorption, bool useVignettingFactors) => new()
        {
            LensFolder = LensFolder,
            IncludeCoatings = coatings,
            IncludeBulkAbsorption = bulkAbsorption,
            UseVignettingFactors = useVignettingFactors,
        };

        [McpServerTool, Description("Set a surface's coating by name, for the polarization analyses. A name resolves to <name>.tfd " +
            "(a ThinFilmDesigner design) in the lens file's folder, then Documents/LensHH-LT/Coatings, then the coatings shipped " +
            "with LensHH-LT (list_coatings). IDEAL (lossless) and ABSORB (opaque) are built in. An empty name removes the coating. " +
            "reversed turns the layer order round: by default the .tfd's substrate is the glass side of the surface.")]
        public string SetCoating(int surface, string name = "", bool reversed = false)
        {
            var sys = _session.System;
            if (surface < 1 || surface >= sys.Surfaces.Count - 1)
                return $"Error: surface must be 1..{sys.Surfaces.Count - 2}.";
            var s = sys.Surfaces[surface];
            s.Coating = name ?? "";
            s.CoatingReversed = reversed;
            if (s.Coating.Length == 0) return $"Surface {surface}: uncoated.";
            string note = CoatingLibrary.IsBuiltIn(s.Coating) || CoatingLibrary.FindFile(s.Coating, LensFolder) != null
                ? "" : $" Warning: {s.Coating}.tfd is not found yet; the analyses fail until it is.";
            return $"Surface {surface}: coating {s.Coating}{(reversed ? " (reversed)" : "")}.{note}";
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
                    lines.Add($"Surface {i}: {sys.Surfaces[i].Coating}{(sys.Surfaces[i].CoatingReversed ? " (reversed)" : "")}");
            return string.Join("\n", lines);
        }

        [McpServerTool, Description("Polarization ray trace of one ray (field and wavelength numbered from 1; px, py normalized pupil " +
            "coordinates): per surface the angle of incidence, s and p amplitudes (flux-normalized) and phases, Fresnel or coating " +
            "T and R, internal transmittance and running transmission; then the exit field, its ellipse and Stokes vector, and the " +
            "3x3 polarization ray-tracing matrix." + Input + Opts)]
        public string PolarizationRayTrace(int field = 1, int wavelength = 0, double px = 0, double py = 1, string input = "unpolarized",
            bool coatings = true, bool bulkAbsorption = true, bool useVignettingFactors = false)
        {
            try
            {
                var sys = _session.ValidSystem;
                int f = field - 1, w = wavelength <= 0 ? sys.PrimaryWavelengthIndex : wavelength - 1;
                if (f < 0 || f >= sys.Fields.Count) return $"Error: field must be 1..{sys.Fields.Count}.";
                if (w < 0 || w >= sys.Wavelengths.Count) return $"Error: wavelength must be 1..{sys.Wavelengths.Count}.";
                double fx = 0.0;
                var r = PolarizationAnalysis.TraceRay(sys, _session.GlassCatalog, sys.Fields[f].Y, px, py, w,
                    PolarizationReport.ParseState(input), Options(coatings, bulkAbsorption, useVignettingFactors), fx, f);
                return PolarizationReport.RayText(r);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException)
            {
                return $"Error: {e.Message}";
            }
        }

        [McpServerTool, Description("Polarization transmission: for every field and wavelength the transmission averaged over the pupil " +
            "for the input state, unpolarized light and X and Y linear light, then each field's chief ray surface by surface. " +
            "gridSize N samples px, py = -1 + 2i/N, i = 0..N, inside the pupil circle (32 = 33 x 33 points); a vignetted ray " +
            "counts 0." + Input + Opts + " savePath also writes the report to a text file.")]
        public string PolarizationTransmission(string input = "unpolarized", int gridSize = 32, bool coatings = true,
            bool bulkAbsorption = true, bool useVignettingFactors = false, string? savePath = null)
        {
            try
            {
                var sys = _session.ValidSystem;
                var res = PolarizationAnalysis.Transmission(sys, _session.GlassCatalog, PolarizationReport.ParseState(input),
                    Math.Clamp(gridSize, 2, 256), Options(coatings, bulkAbsorption, useVignettingFactors));
                var text = PolarizationReport.TransmissionText(res, sys);
                if (!string.IsNullOrWhiteSpace(savePath)) File.WriteAllText(savePath, text);
                return text;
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
            "retardance | cross | jones-amplitude | jones-phase. gridSize N gives (N+1) x (N+1) points." + Input + Opts)]
        public string PolarizationPupilMap(int field = 1, int wavelength = 0, int gridSize = 32, string input = "unpolarized",
            string show = "ellipse", string? svgPath = null, string? savePath = null,
            bool coatings = true, bool bulkAbsorption = true, bool useVignettingFactors = false)
        {
            try
            {
                var sys = _session.ValidSystem;
                int f = field - 1, w = wavelength <= 0 ? sys.PrimaryWavelengthIndex : wavelength - 1;
                if (f < 0 || f >= sys.Fields.Count) return $"Error: field must be 1..{sys.Fields.Count}.";
                if (w < 0 || w >= sys.Wavelengths.Count) return $"Error: wavelength must be 1..{sys.Wavelengths.Count}.";
                var kind = LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(show);
                var map = PolarizationAnalysis.PupilMap(sys, _session.GlassCatalog, f, w, PolarizationReport.ParseState(input),
                    Math.Clamp(gridSize, 2, 256), Options(coatings, bulkAbsorption, useVignettingFactors));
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
                    notes.AppendLine($"Written: {Path.GetFullPath(svgPath)}");
                }
                return PolarizationReport.PupilMapText(map, sys, null, includePoints: false) + notes;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or System.Text.Json.JsonException)
            {
                return $"Error: {e.Message}";
            }
        }
    }
}
