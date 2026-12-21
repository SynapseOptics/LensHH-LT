using System;
using System.Globalization;
using System.IO;
using System.Linq;
using LensHH.Core.IO;
using LensHH.Core.Polarization;
using Spectre.Console;

namespace LensHH.CLI.Commands
{
    public class PolarizationCommand : ICommand
    {
        public string Name => "polarization";
        public string Description => "Polarization ray trace, transmission and pupil maps (coatings, bulk absorption)";

        public string Help => @"[bold]polarization[/] - Polarization analyses (the lens is never changed)
  [green]polarization coat <surface> <name|none> [[reverse]][/]   Set a surface's coating by name
    A name resolves to <name>.tfd (a ThinFilmDesigner design) in the lens file's folder, then
    Documents/LensHH-LT/Coatings, then the coatings shipped with LensHH-LT. IDEAL and ABSORB are built in.
    reverse turns the layer order round (by default the .tfd substrate is the glass side).
  [green]polarization coatings[/]   The coatings found, and each surface's coating
  [green]polarization import <file.dat> [[list]] [[coat=<A,B,...>]] [[ref=<nm>]] [[noref]] [[overwrite]][/]
    Convert layer-stack coatings from a Zemax coating file (COATING.DAT format) to .tfd designs in
    Documents/LensHH-LT/Coatings. list shows what the file holds. Layers in waves are counted at the
    wavelength the file gives above the COAT, else ref= (default: the lens's primary wavelength);
    noref ignores the file's. coat= defaults to every importable coating.
  [green]polarization ray [[field=<n>]] [[wave=<n>]] [[px=<v>]] [[py=<v>]] [[input=<state>]] [[options]][/]
    One ray, surface by surface: amplitudes, Fresnel/coating T and R, internal transmittance,
    the polarization matrix and the exit ellipse. Defaults: field 1, primary wavelength, px 0, py 1.
  [green]polarization transmission [[grid=<n>]] [[input=<state>]] [[options]][/]
    Transmission averaged over the pupil for every field and wavelength (grid 32 = 33 x 33 points),
    then each field's chief ray.
  [green]polarization map [[field=<n>]] [[wave=<n>]] [[grid=<n>]] [[input=<state>]] [[show=<map>]] [[svg=<file.svg>]] [[options]][/]
    Pupil map: the Jones matrix, diattenuation, retardance and exit ellipse at every pupil point.
    Prints the summary and the point table (out= writes it to a file); svg= draws one map:
    show= ellipse (default) | transmission | diattenuation | retardance | cross | jones-amplitude | jones-phase
  input=  unpolarized (default) | x | y | 45 | rcp | lcp | Ex,Ey[[,phaseX,phaseY]] (phases in degrees)
  Options: nocoat (treat every surface as bare)  noabsorb (no bulk absorption)  vignetting (use vignetting factors)
           out=<file.txt> (write the report to a file)";

        public void Execute(Session session, string[] args)
        {
            if (args.Length == 0) { AnsiConsole.MarkupLine(Help); return; }
            if (args[0].Equals("import", StringComparison.OrdinalIgnoreCase)) { Import(session, args); return; }
            var system = session.EnsureValidSystem();
            var glass = session.EnsureGlassCatalog();
            string? lensFolder = string.IsNullOrEmpty(session.CurrentFilePath) ? null : Path.GetDirectoryName(Path.GetFullPath(session.CurrentFilePath));
            try
            {
                var opts = args.Skip(1).ToArray();
                string? Opt(string key) => opts.FirstOrDefault(a => a.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))?.Substring(key.Length + 1);
                bool Flag(string f) => opts.Any(a => a.Equals(f, StringComparison.OrdinalIgnoreCase));
                var options = new PolarizationOptions
                {
                    LensFolder = lensFolder,
                    IncludeCoatings = !Flag("nocoat"),
                    IncludeBulkAbsorption = !Flag("noabsorb"),
                    UseVignettingFactors = Flag("vignetting"),
                };
                int Int(string key, int def) => Opt(key) is { } s ? int.Parse(s, CultureInfo.InvariantCulture) : def;
                double Dbl(string key, double def) => Opt(key) is { } s ? double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture) : def;

                string text;
                switch (args[0].ToLowerInvariant())
                {
                    case "coat":
                    {
                        if (args.Length < 3) throw new ArgumentException("Usage: polarization coat <surface> <name|none> [reverse]");
                        int s = int.Parse(args[1], CultureInfo.InvariantCulture);
                        if (s < 1 || s >= system.Surfaces.Count - 1) throw new ArgumentException($"Surface {s} is not between 1 and {system.Surfaces.Count - 2}.");
                        var name = args[2].Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : args[2];
                        system.Surfaces[s].Coating = name;
                        system.Surfaces[s].CoatingReversed = args.Skip(3).Any(a => a.Equals("reverse", StringComparison.OrdinalIgnoreCase));
                        if (name.Length > 0 && !CoatingLibrary.IsBuiltIn(name) && CoatingLibrary.FindFile(name, lensFolder) == null)
                            AnsiConsole.MarkupLine($"[yellow]Warning: {Markup.Escape(name)}.tfd is not found yet; the analyses will fail until it is.[/]");
                        AnsiConsole.MarkupLine(name.Length == 0 ? $"Surface {s}: uncoated." : $"Surface {s}: coating {Markup.Escape(name)}" + (system.Surfaces[s].CoatingReversed ? " (reversed)." : "."));
                        return;
                    }
                    case "coatings":
                    {
                        var names = CoatingLibrary.AvailableNames(lensFolder);
                        Console.WriteLine("Coatings found: " + string.Join(", ", names));
                        Console.WriteLine("Search folders: " + string.Join("; ", new[] { lensFolder ?? "(lens not saved)" }.Concat(CoatingLibrary.SearchFolders)));
                        for (int i = 1; i < system.Surfaces.Count - 1; i++)
                            if (!string.IsNullOrEmpty(system.Surfaces[i].Coating))
                                Console.WriteLine($"  Surface {i}: {system.Surfaces[i].Coating}{(system.Surfaces[i].CoatingReversed ? " (reversed)" : "")}");
                        return;
                    }
                    case "ray":
                    {
                        int f = Int("field", 1) - 1, w = Int("wave", system.PrimaryWavelengthIndex + 1) - 1;
                        if (f < 0 || f >= system.Fields.Count) throw new ArgumentException($"field must be 1..{system.Fields.Count}");
                        if (w < 0 || w >= system.Wavelengths.Count) throw new ArgumentException($"wave must be 1..{system.Wavelengths.Count}");
                        double fx = 0.0;
                        var r = PolarizationAnalysis.TraceRay(system, glass, system.Fields[f].Y, Dbl("px", 0), Dbl("py", 1), w,
                            PolarizationReport.ParseState(Opt("input")), options, fx, f);
                        text = PolarizationReport.RayText(r);
                        break;
                    }
                    case "transmission":
                    {
                        var res = PolarizationAnalysis.Transmission(system, glass, PolarizationReport.ParseState(Opt("input")),
                            Math.Max(2, Int("grid", 32)), options);
                        text = PolarizationReport.TransmissionText(res, system);
                        break;
                    }
                    case "map":
                    {
                        int f = Int("field", 1) - 1, w = Int("wave", system.PrimaryWavelengthIndex + 1) - 1;
                        if (f < 0 || f >= system.Fields.Count) throw new ArgumentException($"field must be 1..{system.Fields.Count}");
                        if (w < 0 || w >= system.Wavelengths.Count) throw new ArgumentException($"wave must be 1..{system.Wavelengths.Count}");
                        var kind = LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(Opt("show"));
                        var map = PolarizationAnalysis.PupilMap(system, glass, f, w, PolarizationReport.ParseState(Opt("input")),
                            Math.Clamp(Int("grid", 32), 2, 256), options);
                        text = PolarizationReport.PupilMapText(map, system);
                        if (Opt("svg") is { } svgPath)
                        {
                            File.WriteAllText(svgPath, LensHH.Rendering.PolarizationPupilMapRenderer.Render(map, kind,
                                $"Field {f + 1}, wavelength {system.Wavelengths[w].Value.ToString("F4", CultureInfo.InvariantCulture)} µm"));
                            AnsiConsole.MarkupLine($"Written: {Markup.Escape(Path.GetFullPath(svgPath))}");
                            if (Opt("out") == null) text = PolarizationReport.PupilMapText(map, system, null, includePoints: false);
                        }
                        break;
                    }
                    default:
                        AnsiConsole.MarkupLine($"[red]Unknown subcommand: {Markup.Escape(args[0])}[/]");
                        AnsiConsole.MarkupLine(Help);
                        return;
                }
                if (Opt("out") is { } outPath)
                {
                    File.WriteAllText(outPath, text);
                    AnsiConsole.MarkupLine($"Written: {Markup.Escape(Path.GetFullPath(outPath))}");
                }
                else Console.Write(text);
            }
            catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException
                                       or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(e.Message)}[/]");
            }
        }

        /// <summary>polarization import &lt;file.dat&gt; [list] [coat=A,B] [ref=nm] [noref] [overwrite]</summary>
        private static void Import(Session session, string[] args)
        {
            if (args.Length < 2) { AnsiConsole.MarkupLine("[red]Usage: polarization import <file.dat> [list] [coat=<A,B>] [ref=<nm>] [noref] [overwrite][/]"); return; }
            string path = args[1];
            var opts = args.Skip(2).ToArray();
            string? Opt(string key) => opts.FirstOrDefault(a => a.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))?.Substring(key.Length + 1);
            bool Flag(string f) => opts.Any(a => a.Equals(f, StringComparison.OrdinalIgnoreCase));
            try
            {
                if (!File.Exists(path)) throw new FileNotFoundException($"no such file: {path}");
                var list = CoatingFileImport.List(path);
                if (Flag("list"))
                {
                    Console.WriteLine($"{Path.GetFileName(path)}: {list.Count} coatings, {list.Count(e => e.CanImport)} importable.");
                    foreach (var e in list)
                        Console.WriteLine((e.CanImport ? "  " : "  (cannot import) ") + e
                                          + (e.ReferenceNm is double r ? $", file says designed at {r.ToString("0.###", CultureInfo.InvariantCulture)} nm" : ""));
                    return;
                }
                var names = Opt("coat") is { } c
                    ? c.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList()
                    : list.Where(e => e.CanImport).Select(e => e.Name).ToList();
                if (names.Count == 0) throw new ArgumentException($"{Path.GetFileName(path)} has no coating that can be imported.");

                double refNm = 550.0;
                var sys = session.CurrentSystem;
                if (sys != null && sys.Wavelengths.Count > 0)
                    refNm = sys.Wavelengths[Math.Clamp(sys.PrimaryWavelengthIndex, 0, sys.Wavelengths.Count - 1)].Value * 1000.0;
                if (Opt("ref") is { } rs) refNm = double.Parse(rs, NumberStyles.Float, CultureInfo.InvariantCulture);

                string folder = CoatingFolders.UserFolder;
                int ok = 0;
                foreach (var n in names)
                {
                    var r = CoatingFileImport.Import(path, n, folder, refNm, !Flag("noref"), overwrite: Flag("overwrite"));
                    if (r.Ok)
                    {
                        ok++;
                        AnsiConsole.MarkupLine($"[green]Imported {Markup.Escape(r.Name)}[/]: {r.Layers} layer{(r.Layers == 1 ? "" : "s")} ("
                            + string.Join(", ", r.ThicknessNm.Select(t => t.ToString("0.##", CultureInfo.InvariantCulture))) + " nm)");
                        foreach (var note in r.Notes) Console.WriteLine("  - " + note);
                    }
                    else AnsiConsole.MarkupLine($"[red]{Markup.Escape(n)}: {Markup.Escape(r.Error ?? "")}[/]"
                                                + (r.AlreadyExists ? " (add overwrite to replace it)" : ""));
                }
                Console.WriteLine($"{ok} of {names.Count} imported to {folder}.");
            }
            catch (Exception e) when (e is ArgumentException or FormatException or IOException or UnauthorizedAccessException)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(e.Message)}[/]");
            }
        }
    }
}
