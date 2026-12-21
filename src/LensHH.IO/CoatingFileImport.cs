using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LensHH.Core.IO
{
    /// <summary>One coating found in a Zemax coating file (COATING.DAT format).</summary>
    public sealed class CoatingFileEntry
    {
        /// <summary>The coating's name in the file.</summary>
        public string Name { get; internal set; } = string.Empty;

        /// <summary>COAT for a layer stack; TABLE, IDEAL, IDEAL2 or ENCRYPTED otherwise.</summary>
        public string Kind { get; internal set; } = "COAT";

        public int Layers { get; internal set; }

        /// <summary>True when at least one layer is given in waves (is_absolute 0), not µm.</summary>
        public bool UsesWaves { get; internal set; }

        /// <summary>The wavelength (nm) a comment above the COAT says it was designed at, or null.</summary>
        public double? ReferenceNm { get; internal set; }

        /// <summary>Why it cannot be imported, or null when it can.</summary>
        public string? Problem { get; internal set; }

        public bool CanImport => Problem == null;

        public override string ToString()
        {
            if (Problem != null) return $"{Name}: {Problem}";
            return $"{Name}: {Layers} layer{(Layers == 1 ? "" : "s")}" + (UsesWaves ? ", in waves" : "");
        }
    }

    /// <summary>The result of importing one coating.</summary>
    public sealed class CoatingImportResult
    {
        public bool Ok { get; internal set; }
        public string? Error { get; internal set; }

        /// <summary>True when the import was refused because the .tfd already exists.</summary>
        public bool AlreadyExists { get; internal set; }

        /// <summary>The coating name a surface uses (the .tfd's name).</summary>
        public string Name { get; internal set; } = string.Empty;

        /// <summary>The .tfd written.</summary>
        public string Path { get; internal set; } = string.Empty;

        public int Layers { get; internal set; }

        /// <summary>Physical thickness of each layer in nm, layer 1 first.</summary>
        public double[] ThicknessNm { get; internal set; } = new double[0];

        /// <summary>The wavelength (nm) waves were counted at, or null when every layer was in µm.</summary>
        public double? ReferenceNm { get; internal set; }

        /// <summary>What a person should know about the conversion.</summary>
        public string[] Notes { get; internal set; } = new string[0];

        public override string ToString()
        {
            if (!Ok) return Error ?? "import failed";
            var sb = new StringBuilder();
            sb.Append($"Imported {Name}: {Layers} layer{(Layers == 1 ? "" : "s")} → {Path}");
            foreach (var n in Notes) sb.Append("\n  - ").Append(n);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Imports layer-stack coatings from a Zemax coating file (the COATING.DAT format) as
    /// ThinFilmDesigner designs (<c>.tfd</c>), so a surface can then name them like any other coating.
    ///
    /// The file format: <c>MATE name</c> blocks of rows <c>wavelength(µm) n k</c> (k negative for an
    /// absorber), and <c>COAT name</c> blocks of layers <c>material thickness [is_absolute] [loop]
    /// [taper]</c>. is_absolute 1 is a physical thickness in µm; 0 (the default) is an optical
    /// thickness in waves at a reference wavelength. TABLE, IDEAL, IDEAL2 and ENCRYPTED coatings
    /// describe their effect rather than their layers and are listed but not imported.
    ///
    /// What the conversion does:
    /// <list type="bullet">
    /// <item>each MATE becomes a TABLE material (linear between rows, held at the ends; one row is a
    /// constant), with k made non-negative (k = −k in the file). Positive imaginary parts below 1e-3
    /// are rounding and read as 0; larger ones are refused.</item>
    /// <item>thicknesses become physical nm. A layer in waves is t·λ₀/n(λ₀), λ₀ being the reference
    /// wavelength a comment above the COAT gives ("designed at 550 nm"), or else the one the caller
    /// gives (normally the lens's primary wavelength). The physical thickness is then fixed, so the
    /// layer no longer follows a later change of wavelength.</item>
    /// <item>loops are refused (write the layers out in full); a taper is ignored, with a note, and
    /// the layers are taken at their nominal thickness.</item>
    /// <item>the file gives no substrate. The .tfd gets glass of n = 1.52; on a lens surface the
    /// lens's own media replace it, so it only matters on a mirror, behind the last layer.</item>
    /// </list>
    /// </summary>
    public static class CoatingFileImport
    {
        /// <summary>The substrate written into the .tfd (the coating file names none).</summary>
        public const double SubstrateIndex = 1.52;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly string[] Keywords = { "MATE", "TAPR", "COAT", "TABLE", "IDEAL", "IDEAL2", "ENCRYPTED" };

        private static readonly Regex ReferencePattern = new Regex(
            @"(?i)(?:designed\s+at|reference\s+wavelength)\D*?([0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)\s*(nm|um|µm|microns?)?",
            RegexOptions.Compiled);

        // ---- reading the file ------------------------------------------------------------------

        private sealed class Section
        {
            public string Keyword = "";
            public string Name = "";
            public int Start, End;          // lines [Start, End): the keyword line first
        }

        private sealed class Layer
        {
            public string Material = "";
            public double Thickness;
            public bool Absolute;
            public int Loop;
            public string? Taper;
            public int Line;
        }

        private sealed class ParsedFile
        {
            public List<string> Lines = new List<string>();
            public List<Section> Sections = new List<Section>();

            public Section? Find(string keyword, string name) => Sections.FirstOrDefault(s =>
                s.Keyword == keyword && s.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static ParsedFile Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            Encoding enc;
            int skip = 0;
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) { enc = new UnicodeEncoding(false, true); skip = 2; }
            else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) { enc = new UnicodeEncoding(true, true); skip = 2; }
            else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) { enc = new UTF8Encoding(false); skip = 3; }
            else enc = new UTF8Encoding(false);
            string text = enc.GetString(bytes, skip, bytes.Length - skip);
            return Parse(text);
        }

        private static ParsedFile Parse(string text)
        {
            var f = new ParsedFile();
            f.Lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
            for (int i = 0; i < f.Lines.Count; i++)
            {
                var kw = KeywordOf(f.Lines[i]);
                if (kw == null) continue;
                var w = Words(f.Lines[i]);
                int end = i + 1;
                while (end < f.Lines.Count && KeywordOf(f.Lines[end]) == null && !IsComment(f.Lines[end])) end++;
                while (end > i + 1 && f.Lines[end - 1].Trim().Length == 0) end--;
                f.Sections.Add(new Section { Keyword = kw, Name = w.Length > 1 ? w[1] : "", Start = i, End = end });
            }
            return f;
        }

        private static string[] Words(string line) =>
            line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        private static bool IsComment(string line) => line.TrimStart().StartsWith("!", StringComparison.Ordinal);

        private static string? KeywordOf(string line)
        {
            var w = Words(line);
            if (w.Length == 0) return null;
            return Keywords.FirstOrDefault(k => k.Equals(w[0], StringComparison.OrdinalIgnoreCase));
        }

        private static bool Number(string s, out double v) => double.TryParse(s, NumberStyles.Float, Inv, out v);

        private static List<Layer> LayersOf(ParsedFile f, Section coat)
        {
            var layers = new List<Layer>();
            for (int i = coat.Start + 1; i < coat.End; i++)
            {
                var w = Words(f.Lines[i]);
                if (w.Length == 0) continue;
                if (w.Length < 2 || !Number(w[1], out double t))
                    throw new FormatException($"line {i + 1}: a COAT layer is 'material thickness [is_absolute] [loop] [taper]', not '{f.Lines[i].Trim()}'");
                int absolute = 0, loop = 0;
                if (w.Length > 2 && !int.TryParse(w[2], NumberStyles.Integer, Inv, out absolute))
                    throw new FormatException($"line {i + 1}: is_absolute is 0 or 1, not '{w[2]}'");
                if (absolute != 0 && absolute != 1)
                    throw new FormatException($"line {i + 1}: is_absolute is 0 (waves) or 1 (µm), not {absolute}");
                if (w.Length > 3 && !int.TryParse(w[3], NumberStyles.Integer, Inv, out loop))
                    throw new FormatException($"line {i + 1}: the loop index is a whole number, not '{w[3]}'");
                if (!(t >= 0) || double.IsInfinity(t))
                    throw new FormatException($"line {i + 1}: a layer thickness must be 0 or more, not {w[1]}");
                layers.Add(new Layer
                {
                    Material = w[0], Thickness = t, Absolute = absolute == 1, Loop = loop,
                    Taper = w.Length > 4 ? w[4] : null, Line = i + 1
                });
            }
            return layers;
        }

        /// <summary>A MATE's rows as [λ µm, n, k ≥ 0], sorted, one per wavelength; a note when tiny
        /// positive imaginary parts (gain in the file's convention) were read as 0.</summary>
        private static double[][] RowsOf(ParsedFile f, Section mate, out string? note)
        {
            note = null;
            var raw = new List<double[]>();
            for (int i = mate.Start + 1; i < mate.End; i++)
            {
                var w = Words(f.Lines[i]);
                if (w.Length == 0) continue;
                if (w.Length < 3 || !Number(w[0], out double l) || !Number(w[1], out double n) || !Number(w[2], out double k))
                    throw new FormatException($"line {i + 1}: a MATE row is 'wavelength real imaginary', not '{f.Lines[i].Trim()}'");
                if (!(l > 0) || !(n > 0))
                    throw new FormatException($"line {i + 1}: MATE {mate.Name} needs a wavelength and an index above 0");
                raw.Add(new[] { l, n, k });
            }
            if (raw.Count == 0) throw new FormatException($"MATE {mate.Name} has no rows");
            var gain = raw.Where(r => r[2] > 0.0).OrderByDescending(r => r[2]).FirstOrDefault();
            if (gain != null)
            {
                if (gain[2] >= 1e-3)
                    throw new FormatException(
                        $"MATE {mate.Name} has a positive imaginary part ({gain[2].ToString("G4", Inv)} at {gain[0].ToString("0.####", Inv)} µm), "
                        + "which the coating file format treats as gain; an absorber's is negative there");
                note = $"MATE {mate.Name} has positive imaginary parts up to {gain[2].ToString("G2", Inv)} (rounding); they are read as k = 0";
            }
            return raw.Select(r => new[] { r[0], r[1], Math.Max(0.0, -r[2]) })
                      .GroupBy(r => r[0]).Select(g => g.First()).OrderBy(r => r[0]).ToArray();
        }

        private static double? ReferenceNmOf(ParsedFile f, Section coat)
        {
            for (int i = coat.Start - 1; i >= 0 && IsComment(f.Lines[i]); i--)
            {
                var m = ReferencePattern.Match(f.Lines[i].TrimStart().TrimStart('!'));
                if (!m.Success) continue;
                double v = double.Parse(m.Groups[1].Value, Inv);
                string unit = m.Groups[2].Value.ToLowerInvariant();
                bool nm = unit == "nm" || (unit.Length == 0 && v > 50.0);
                double r = nm ? v : v * 1000.0;
                if (r > 0.0) return r;
            }
            return null;
        }

        private static (double N, double K) Interpolate(double[][] rows, double um)
        {
            if (rows.Length == 1 || um <= rows[0][0]) return (rows[0][1], rows[0][2]);
            var last = rows[rows.Length - 1];
            if (um >= last[0]) return (last[1], last[2]);
            int i = 1;
            while (rows[i][0] < um) i++;
            double t = (um - rows[i - 1][0]) / (rows[i][0] - rows[i - 1][0]);
            return (rows[i - 1][1] + t * (rows[i][1] - rows[i - 1][1]), rows[i - 1][2] + t * (rows[i][2] - rows[i - 1][2]));
        }

        // ---- listing ---------------------------------------------------------------------------

        /// <summary>Every coating in the file, in file order: the layer stacks (COAT) first as they
        /// appear, then those defined by their effect, which cannot be imported.</summary>
        public static List<CoatingFileEntry> List(string path)
        {
            var f = Read(path);
            var list = new List<CoatingFileEntry>();
            foreach (var s in f.Sections)
            {
                if (s.Keyword == "MATE" || s.Keyword == "TAPR") continue;
                var e = new CoatingFileEntry { Name = s.Name, Kind = s.Keyword };
                if (s.Keyword != "COAT")
                {
                    e.Problem = s.Keyword == "ENCRYPTED"
                        ? "an encrypted coating; its layers cannot be read"
                        : $"a {s.Keyword} coating, defined by its effect rather than by layers";
                }
                else if (s.Name.StartsWith("I.", StringComparison.OrdinalIgnoreCase))
                {
                    e.Kind = "IDEAL";
                    e.Problem = "an ideal transmission coating (I.xx), not a layer stack; use IDEAL instead";
                }
                else
                {
                    try
                    {
                        var layers = LayersOf(f, s);
                        e.Layers = layers.Count;
                        e.UsesWaves = layers.Any(l => !l.Absolute);
                        e.ReferenceNm = ReferenceNmOf(f, s);
                        if (layers.Count == 0) e.Problem = "has no layers";
                        else if (layers.Any(l => l.Loop != 0)) e.Problem = "uses a loop index, which import does not expand";
                        else
                        {
                            foreach (var name in layers.Select(l => l.Material).Distinct(StringComparer.OrdinalIgnoreCase))
                            {
                                var mate = f.Find("MATE", name);
                                if (mate == null) { e.Problem = $"uses {name}, which has no MATE in this file"; break; }
                                RowsOf(f, mate, out _);
                            }
                        }
                    }
                    catch (FormatException ex) { e.Problem = ex.Message; }
                }
                list.Add(e);
            }
            return list;
        }

        // ---- importing -------------------------------------------------------------------------

        /// <summary>A file name made from a coating name: characters a file system refuses become _.</summary>
        public static string SafeName(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in name.Trim()) sb.Append(Array.IndexOf(bad, c) >= 0 || c == ' ' ? '_' : c);
            var r = sb.ToString().Trim('.');
            return r.Length == 0 ? "COATING" : r;
        }

        /// <summary>
        /// Imports one COAT from <paramref name="path"/> as <c>&lt;saveAs or its name&gt;.tfd</c> in
        /// <paramref name="destinationFolder"/> (created if missing).
        /// </summary>
        /// <param name="referenceNm">The wavelength waves are counted at when the file does not say
        /// (normally the lens's primary wavelength); needed only for a coating in waves.</param>
        /// <param name="useFileReference">When false, <paramref name="referenceNm"/> is used even when
        /// the file names one.</param>
        /// <param name="overwrite">Replace a .tfd of the same name; otherwise the import is refused
        /// with <see cref="CoatingImportResult.AlreadyExists"/>.</param>
        public static CoatingImportResult Import(string path, string coating, string destinationFolder,
                                                 double? referenceNm = null, bool useFileReference = true,
                                                 string? saveAs = null, bool overwrite = false)
        {
            var res = new CoatingImportResult();
            try
            {
                if (!File.Exists(path)) return Fail(res, $"no such file: {path}");
                var f = Read(path);
                string fileName = System.IO.Path.GetFileName(path);
                var coat = f.Find("COAT", coating);
                if (coat == null)
                {
                    var other = f.Sections.FirstOrDefault(s => s.Keyword != "MATE" && s.Keyword != "TAPR"
                        && s.Name.Equals(coating.Trim(), StringComparison.OrdinalIgnoreCase));
                    return Fail(res, other != null
                        ? $"{other.Name} is a {other.Keyword} coating, defined by its effect rather than by layers, so it cannot be imported"
                        : $"{fileName} has no coating called {coating}");
                }
                if (coat.Name.StartsWith("I.", StringComparison.OrdinalIgnoreCase))
                    return Fail(res, $"{coat.Name} is an ideal transmission coating, not a layer stack; use IDEAL instead");

                var layers = LayersOf(f, coat);
                if (layers.Count == 0) return Fail(res, $"{coat.Name} has no layers");
                if (layers.Any(l => l.Loop != 0))
                    return Fail(res, $"{coat.Name} uses a loop index, which import does not expand; write its layers out in full");

                var notes = new List<string>();
                if (layers.Any(l => l.Taper != null))
                    notes.Add($"{coat.Name} is tapered across the surface; its layers are taken at their nominal thickness");

                // Materials, in order of first use.
                var matIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var mats = new List<(string Name, double[][] Rows)>();
                foreach (var name in layers.Select(l => l.Material))
                {
                    if (matIndex.ContainsKey(name)) continue;
                    var mate = f.Find("MATE", name);
                    if (mate == null) return Fail(res, $"{coat.Name} uses {name}, which has no MATE in {fileName}");
                    var rows = RowsOf(f, mate, out var note);
                    if (note != null) notes.Add(note);
                    matIndex[name] = mats.Count;
                    mats.Add((mate.Name, rows));
                }

                // Reference wavelength for layers in waves.
                double? fileRef = ReferenceNmOf(f, coat);
                double? refNm = null;
                if (layers.Any(l => !l.Absolute))
                {
                    if (useFileReference && fileRef != null)
                    {
                        refNm = fileRef;
                        notes.Add($"thicknesses in waves are counted at {refNm.Value.ToString("0.###", Inv)} nm, which the file says it was designed at");
                    }
                    else if (referenceNm is double r && r > 0)
                    {
                        refNm = r;
                        notes.Add($"thicknesses in waves are counted at {r.ToString("0.###", Inv)} nm"
                                  + (fileRef == null ? " (the file does not say which wavelength they are at)" : ""));
                    }
                    else
                        return Fail(res, $"{coat.Name} gives thicknesses in waves; say which wavelength they are counted at");
                    notes.Add("those layers now have a fixed physical thickness; they no longer follow a change of wavelength");
                }

                var thick = new double[layers.Count];
                for (int i = 0; i < layers.Count; i++)
                {
                    var l = layers[i];
                    if (l.Absolute) { thick[i] = l.Thickness * 1000.0; continue; }
                    var (n, _) = Interpolate(mats[matIndex[l.Material]].Rows, refNm!.Value / 1000.0);
                    thick[i] = l.Thickness * refNm.Value / n;
                }

                string tfdName = SafeName(string.IsNullOrWhiteSpace(saveAs) ? coat.Name : saveAs!);
                Directory.CreateDirectory(destinationFolder);
                string outPath = System.IO.Path.Combine(destinationFolder, tfdName + ".tfd");
                res.Name = tfdName;
                res.Path = outPath;
                if (File.Exists(outPath) && !overwrite)
                {
                    res.AlreadyExists = true;
                    return Fail(res, $"{tfdName}.tfd already exists in {destinationFolder}");
                }

                notes.Add($"the file gives no substrate: the .tfd has glass of n = {SubstrateIndex.ToString("0.00", Inv)}, "
                          + "which a lens surface replaces with its own media (it matters only on a mirror)");

                File.WriteAllText(outPath, Tfd(tfdName, fileName, coat.Name, mats, layers.Select(l => matIndex[l.Material]).ToArray(),
                                               thick, refNm ?? fileRef ?? referenceNm ?? 550.0), new UTF8Encoding(false));
                res.Ok = true;
                res.Layers = layers.Count;
                res.ThicknessNm = thick;
                res.ReferenceNm = refNm;
                res.Notes = notes.ToArray();
                return res;
            }
            catch (FormatException e) { return Fail(res, e.Message); }
            catch (IOException e) { return Fail(res, $"could not read or write: {e.Message}"); }
            catch (UnauthorizedAccessException e) { return Fail(res, $"could not read or write: {e.Message}"); }
        }

        private static CoatingImportResult Fail(CoatingImportResult r, string why)
        {
            r.Ok = false;
            r.Error = why;
            return r;
        }

        // ---- writing the .tfd ------------------------------------------------------------------

        /// <summary>A ThinFilmDesigner design (Version 2): the stack, its materials as tables, air
        /// in front, glass behind, and a 400–800 nm grid (clipped to the materials' data), so the file
        /// also opens in ThinFilmDesigner.</summary>
        private static string Tfd(string name, string fileName, string coatName, List<(string Name, double[][] Rows)> mats,
                                  int[] layerMat, double[] thicknessNm, double referenceNm)
        {
            // Grid: where every material has data (a one-row material has data everywhere).
            double lo = 400, hi = 800;
            foreach (var m in mats.Where(m => m.Rows.Length > 1))
            {
                lo = Math.Max(lo, m.Rows[0][0] * 1000.0);
                hi = Math.Min(hi, m.Rows[m.Rows.Length - 1][0] * 1000.0);
            }
            if (!(hi > lo)) { lo = referenceNm; hi = referenceNm; }
            int count = hi > lo ? 81 : 1;
            var grid = Enumerable.Range(0, count).Select(i => count == 1 ? lo : Math.Round(lo + (hi - lo) * i / (count - 1), 6)).ToArray();

            var buf = new MemoryStream();
            using (var w = new Utf8JsonWriter(buf, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteNumber("Version", 2);
                w.WriteString("Name", name);
                w.WriteString("Source", $"Imported from {fileName}, COAT {coatName}");
                w.WriteString("Notes", "Imported by LensHH-LT from a Zemax coating file. Materials are the file's n, k tables; "
                                       + "thicknesses are physical. The file gives no substrate, so glass of n = 1.52 is assumed; "
                                       + "on a lens surface the lens's own media replace the incident medium and substrate.");
                w.WriteStartArray("Wavelength");
                foreach (var g in grid) w.WriteNumberValue(g);
                w.WriteEndArray();

                w.WriteStartArray("Materials");
                foreach (var m in mats) WriteTableMaterial(w, m.Name, m.Rows, grid, $"{fileName}, MATE {m.Name}");
                w.WriteEndArray();

                w.WriteStartArray("Layers");
                for (int i = 0; i < layerMat.Length; i++)
                {
                    w.WriteStartObject();
                    w.WriteNumber("Material", layerMat[i]);
                    w.WriteNumber("Thickness", thicknessNm[i]);
                    w.WriteBoolean("Variable", false);
                    w.WriteEndObject();
                }
                w.WriteEndArray();

                w.WriteStartArray("Points");
                w.WriteStartObject();
                w.WriteNumber("Wavelength", referenceNm);
                w.WriteNumber("AngleDegrees", 0);
                w.WriteEndObject();
                w.WriteEndArray();

                w.WritePropertyName("Incident");
                WriteConstant(w, "air", 1.0, grid.Length, "n = 1 exactly");
                w.WritePropertyName("Exit");
                WriteConstant(w, "glass", SubstrateIndex, grid.Length, "assumed: the coating file gives no substrate");

                w.WriteStartArray("Operands");
                w.WriteEndArray();
                w.WriteString("Norm", "L2");
                w.WriteString("WavelengthUnit", "nm");
                w.WriteString("ThicknessUnit", "nm");
                w.WriteNumber("ReferenceWavelength", referenceNm);
                w.WriteEndObject();
            }
            return Encoding.UTF8.GetString(buf.ToArray());
        }

        private static void WriteTableMaterial(Utf8JsonWriter w, string name, double[][] rows, double[] gridNm, string source)
        {
            w.WriteStartObject();
            w.WriteString("Name", name);
            w.WriteStartArray("N");
            foreach (var g in gridNm) w.WriteNumberValue(Interpolate(rows, g / 1000.0).N);
            w.WriteEndArray();
            w.WriteStartArray("K");
            foreach (var g in gridNm) w.WriteNumberValue(Interpolate(rows, g / 1000.0).K);
            w.WriteEndArray();
            w.WriteStartObject("Model");
            if (rows.Length == 1)
            {
                w.WriteString("Kind", "CONSTANT");
                w.WriteStartArray("Coefficients");
                w.WriteNumberValue(rows[0][1]);
                w.WriteNumberValue(rows[0][2]);
                w.WriteEndArray();
            }
            else
            {
                w.WriteString("Kind", "TABLE");
                w.WriteStartArray("Coefficients");
                w.WriteEndArray();
                w.WriteStartArray("Table");
                foreach (var r in rows)
                {
                    w.WriteStartArray();
                    w.WriteNumberValue(r[0]);
                    w.WriteNumberValue(r[1]);
                    w.WriteNumberValue(r[2]);
                    w.WriteEndArray();
                }
                w.WriteEndArray();
            }
            w.WriteString("Source", source);
            w.WriteBoolean("IsCatalogueGlass", false);
            w.WriteEndObject();
            w.WriteEndObject();
        }

        private static void WriteConstant(Utf8JsonWriter w, string name, double n, int points, string source)
        {
            w.WriteStartObject();
            w.WriteString("Name", name);
            w.WriteStartArray("N");
            for (int i = 0; i < points; i++) w.WriteNumberValue(n);
            w.WriteEndArray();
            w.WriteStartArray("K");
            for (int i = 0; i < points; i++) w.WriteNumberValue(0.0);
            w.WriteEndArray();
            w.WriteStartObject("Model");
            w.WriteString("Kind", "CONSTANT");
            w.WriteStartArray("Coefficients");
            w.WriteNumberValue(n);
            w.WriteNumberValue(0.0);
            w.WriteEndArray();
            w.WriteString("Source", source);
            w.WriteBoolean("IsCatalogueGlass", false);
            w.WriteEndObject();
            w.WriteEndObject();
        }
    }
}
