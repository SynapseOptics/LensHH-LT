using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LensHH.Core.Enums;
using LensHH.Core.Models;

namespace LensHH.Core.IO
{
    public static class ZmxReader
    {
        public static OpticalSystem Read(string filePath) => Read(filePath, null, out _);

        /// <summary>
        /// Read a .zmx file, and say what was done to bring it in: each OpticStudio table glass
        /// (<c>GLAS NAME.ZTG</c>) is converted — added to the user's TABLE catalog, or made a
        /// model glass — or reported missing. <paramref name="glassMgr"/>, when given, is loaded
        /// with any glass added, so the lens resolves at once.
        /// </summary>
        public static OpticalSystem Read(string filePath, Glass.GlassCatalogManager? glassMgr,
                                         out IReadOnlyList<string> importNotes)
        {
            var system = ReadCore(filePath);
            var notes = ResolveTableGlasses(system, filePath, glassMgr);
            if (glassMgr != null)
                notes.AddRange(LoadLensCatalogs(system, filePath, glassMgr));
            var lines = ReadFileLines(filePath);
            notes.AddRange(ResolveFloatByStopSize(system, lines, glassMgr));
            notes.AddRange(ConvertImageHeightFields(system, lines, glassMgr));
            importNotes = notes;
            return system;
        }

        /// <summary>
        /// OpticStudio's "Float by Stop Size" aperture makes the entrance pupil the paraxial image
        /// of the stop: the paraxial marginal ray reaches the stop at its semi-diameter. LensHH-LT
        /// has no floating aperture, so it gets that EPD as a fixed value. ReadCore can only set
        /// 2 × the stop semi-diameter, which is right only when nothing stands before the stop;
        /// the Cox inverse telephoto got EPD 0.332 where the stop's image is 0.264 (F/2.86 for F/3.59).
        /// A paraxial ray parallel to the axis has the same height at the entrance pupil and at
        /// the object side of surface 1, so its height at the stop per unit height is the pupil
        /// magnification, for an object at any distance.
        /// </summary>
        private static List<string> ResolveFloatByStopSize(OpticalSystem system, string[] lines,
                                                           Glass.GlassCatalogManager? glassMgr)
        {
            var notes = new List<string>();
            if (!lines.Any(l => l.StartsWith("FLOA")) || system.Aperture.Type != ApertureType.EPD) return notes;

            var inv = CultureInfo.InvariantCulture;
            int stop = system.StopSurfaceIndex;
            double stopSd = stop > 0 && stop < system.Surfaces.Count ? system.Surfaces[stop].SemiDiameter : 0;
            if (!(stopSd > 0))
            {
                notes.Add(string.Format(inv, "The aperture floats by stop size, but the stop has no semi-diameter; the entrance pupil diameter was set to {0:0.######}.", system.Aperture.Value));
                return notes;
            }
            if (glassMgr == null || stop == 1)
            {
                if (stop != 1)
                    notes.Add(string.Format(inv, "The aperture floats by stop size; with no glass catalog to trace with, the entrance pupil diameter was set to twice the stop semi-diameter ({0:0.######}).", system.Aperture.Value));
                return notes;
            }

            double magnification;
            try
            {
                double wlUm = system.Wavelengths.Count > 0
                    ? system.Wavelengths[Math.Max(0, system.PrimaryWavelengthIndex)].Value : 0.58756;
                var indices = glassMgr.BuildRefractiveIndexArray(system, wlUm);
                var (a, _, c, _) = new RayTrace.ParaxialRayTracer(system, indices).ComputeSubsystemMatrix(1, stop - 1);
                double gap = system.Surfaces[stop - 1].Thickness;
                magnification = a + c * (double.IsInfinity(gap) || Math.Abs(gap) >= 1e10 ? 0 : gap);
            }
            catch (Exception) { magnification = double.NaN; }

            if (!(Math.Abs(magnification) > 1e-12) || double.IsNaN(magnification) || double.IsInfinity(magnification))
            {
                notes.Add(string.Format(inv, "The aperture floats by stop size, and the paraxial image of the stop could not be found; the entrance pupil diameter was set to twice the stop semi-diameter ({0:0.######}).", system.Aperture.Value));
                return notes;
            }

            double epd = 2.0 * stopSd / Math.Abs(magnification);
            system.Aperture = new Aperture(ApertureType.EPD, epd);
            notes.Add(string.Format(inv, "The aperture floats by stop size, which LensHH-LT does not have; it was set to the entrance pupil diameter that fills the stop (semi-diameter {0:0.######}) at the primary wavelength: EPD {1:0.########}. It stays fixed from here on, so a change to the stop or the lens before it no longer resizes the pupil.", stopSd, epd));
            return notes;
        }

        /// <summary>
        /// LensHH-LT fields are object angles or object heights. OpticStudio can also give a
        /// field as the image height it lands at, paraxial (FTYP 2) or real (FTYP 3); those used
        /// to be read as object angles, so 0-20 mm of image height became 0-20 degrees and an
        /// SCT's off-axis rays all failed. Each image height is now turned into the object field
        /// that reaches it at the primary wavelength: an angle for an object at infinity, else an
        /// object height. A paraxial image height scales with tan(angle) or object height, so one
        /// paraxial trace gives every field; a real image height is solved with the chief ray.
        /// </summary>
        private static List<string> ConvertImageHeightFields(OpticalSystem system, string[] lines,
                                                             Glass.GlassCatalogManager? glassMgr)
        {
            var notes = new List<string>();
            int code = ReadFieldTypeCode(lines);
            if (code != 2 && code != 3) return notes;

            var inv = CultureInfo.InvariantCulture;
            string kind = code == 2 ? "paraxial image heights" : "real image heights";
            bool atInfinity = system.Surfaces.Count > 0 && double.IsInfinity(system.Surfaces[0].Thickness);
            system.FieldType = atInfinity ? FieldType.ObjectAngle : FieldType.ObjectHeight;
            string unit = atInfinity ? "°" : " mm";
            var heights = system.Fields.Select(f => f.Y).ToList();

            if (glassMgr == null)
            {
                notes.Add($"The fields are {kind} in mm, which LensHH-LT does not have; with no glass catalog to trace with, they were kept as object {(atInfinity ? "angles" : "heights")} and need converting.");
                FieldValidation.FilterImportedFields(system);
                return notes;
            }

            int wave = Math.Max(0, system.Wavelengths.FindIndex(w => w.IsPrimary));
            const double refField = 1.0;   // 1 degree or 1 mm: the paraxial reference field
            var savedFields = system.Fields;
            double paraxialAtRef;
            try
            {
                system.Fields = new List<Field> { new Field { Y = 0 }, new Field { Y = refField } };
                paraxialAtRef = Analysis.SystemDataCalculator.Calculate(system, glassMgr).ParaxialImageHeight;
            }
            finally { system.Fields = savedFields; }

            if (!(Math.Abs(paraxialAtRef) > 1e-12) || double.IsNaN(paraxialAtRef))
            {
                notes.Add($"The fields are {kind} in mm, which LensHH-LT does not have, and the paraxial image height could not be found to convert them; they were kept as object {(atInfinity ? "angles" : "heights")}.");
                FieldValidation.FilterImportedFields(system);
                return notes;
            }

            // Paraxial image height per unit of tan(angle) (or per mm of object height).
            double perUnit = Math.Abs(paraxialAtRef) / (atInfinity ? Math.Tan(refField * Math.PI / 180.0) : refField);
            double Paraxial(double h) => atInfinity
                ? Math.Atan(Math.Abs(h) / perUnit) * 180.0 / Math.PI * Math.Sign(h)
                : Math.Abs(h) / perUnit * Math.Sign(h);

            double? RealImageY(double field)
            {
                var r = Analysis.RayTraceListing.Trace(system, glassMgr, field, 0.0, 0.0, wave);
                if (!r.Success || r.Surfaces.Count == 0) return null;
                return Math.Abs(r.Surfaces[r.Surfaces.Count - 1].Y);
            }

            int unsolved = 0;
            for (int i = 0; i < system.Fields.Count; i++)
            {
                double h = heights[i];
                double field = Paraxial(h);
                if (code == 3 && h != 0)
                {
                    // Secant on |y_image(field)| = |h|, from the paraxial answer.
                    double target = Math.Abs(h), x0 = field, x1 = field * 1.001;
                    double? y0 = RealImageY(x0), y1 = RealImageY(x1);
                    bool solved = false;
                    for (int it = 0; it < 30 && y0.HasValue && y1.HasValue; it++)
                    {
                        double f0 = y0.Value - target, f1 = y1.Value - target;
                        if (Math.Abs(f1) <= 1e-9 * Math.Max(1.0, target)) { field = x1; solved = true; break; }
                        if (f1 == f0) break;
                        double x2 = x1 - f1 * (x1 - x0) / (f1 - f0);
                        x0 = x1; y0 = y1; x1 = x2; y1 = RealImageY(x1);
                    }
                    if (!solved) unsolved++;
                }
                system.Fields[i].Y = field;
            }
            FieldValidation.FilterImportedFields(system);

            string list = string.Join(", ", heights.Select(h => h.ToString("0.###", inv)));
            string converted = string.Join(", ", system.Fields.Select(f => f.Y.ToString("0.######", inv) + unit));
            notes.Add($"The fields were {kind} ({list} mm), which LensHH-LT does not have; they were converted to the object {(atInfinity ? "angles" : "heights")} that reach them at the primary wavelength: {converted}." +
                      (unsolved > 0 ? $" {unsolved} could not be solved with a real ray and use the paraxial value." : ""));
            return notes;
        }

        /// <summary>The OpticStudio field type code on the FTYP line (0 if absent).</summary>
        private static int ReadFieldTypeCode(string[] lines)
        {
            foreach (var line in lines)
            {
                if (!line.StartsWith("FTYP")) continue;
                var parts = SplitLine(line);
                return parts.Length > 1 && int.TryParse(parts[1], out int code) ? code : 0;
            }
            return 0;
        }

        /// <summary>
        /// The catalogs on the lens's GCAT line that it needs and LensHH-LT does not have. A glass
        /// that resolves from no loaded catalog is looked for in the lens's own catalogs — found
        /// beside the lens or in OpticStudio's glass folder (Documents\Zemax\Glasscat) — and a
        /// catalog that holds one is copied into the user's glass folder and loaded, so the lens
        /// opens with it again. OpticStudio's Code V converter, for one, writes formula-defined
        /// private glasses into a catalog of its own, CODEV_CONVERTED. A catalog LensHH-LT already
        /// has is never replaced, and a catalog the lens lists but does not use is left alone.
        /// </summary>
        private static List<string> LoadLensCatalogs(OpticalSystem system, string lensPath,
                                                     Glass.GlassCatalogManager glassMgr)
        {
            var notes = new List<string>();
            var unresolved = system.Surfaces
                .Select(s => s.Material)
                .Where(m => !string.IsNullOrWhiteSpace(m)
                            && !m!.Equals("MIRROR", StringComparison.OrdinalIgnoreCase)
                            && !m.EndsWith(".ZTG", StringComparison.OrdinalIgnoreCase)
                            && glassMgr.GetGlass(m, system.GlassCatalogs) == null)
                .Select(m => m!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (unresolved.Count == 0) return notes;

            foreach (var catalog in system.GlassCatalogs.ToList())
            {
                if (unresolved.Count == 0) break;
                if (glassMgr.LoadedCatalogs.Contains(catalog, StringComparer.OrdinalIgnoreCase)) continue;

                string? file = TableGlass.FindCatalog(catalog + ".AGF", lensPath);
                if (file == null)
                {
                    notes.Add($"The lens's glass catalog {catalog} was not found beside the lens or in Documents\\Zemax\\Glasscat.");
                    continue;
                }

                var names = Glass.AgfReader.Read(file).Select(g => g.Name).ToList();
                var provides = unresolved.Where(u => names.Contains(u, StringComparer.OrdinalIgnoreCase)).ToList();
                if (provides.Count == 0) continue;

                int before = glassMgr.ListedValueCorrections.Count;
                UserGlassCatalog.AddCatalogFile(file, glassMgr);
                notes.Add($"Glass catalog {catalog} ({names.Count} glasses, for {string.Join(", ", provides)}) loaded from {file} and copied to your glass folder.");
                foreach (var correction in glassMgr.ListedValueCorrections.Skip(before))
                    notes.Add(correction);
                unresolved.RemoveAll(u => provides.Contains(u, StringComparer.OrdinalIgnoreCase));
            }
            return notes;
        }

        /// <summary>
        /// The surfaces whose glass is an OpticStudio table glass. The table (six or more points)
        /// is fitted with the Schott formula and added to the user's TABLE catalog under the file's
        /// name; a shorter table is fitted with a Conrady curve and becomes a model glass — which
        /// is exact for the three-point tables OpticStudio's Code V converter writes for a Code V
        /// private glass, a model glass being a Conrady curve. A table that cannot be found is left
        /// named, so the surface shows as an unresolved glass, and reported.
        /// </summary>
        private static List<string> ResolveTableGlasses(OpticalSystem system, string lensPath,
                                                        Glass.GlassCatalogManager? glassMgr)
        {
            var notes = new List<string>();
            var done = new Dictionary<string, Action<Surface>>(StringComparer.OrdinalIgnoreCase);
            var inv = CultureInfo.InvariantCulture;

            for (int i = 0; i < system.Surfaces.Count; i++)
            {
                var s = system.Surfaces[i];
                string? mat = s.Material;
                if (string.IsNullOrEmpty(mat) || !mat!.EndsWith(".ZTG", StringComparison.OrdinalIgnoreCase)) continue;

                if (!done.TryGetValue(mat, out var apply))
                {
                    string? file = TableGlass.Find(mat, lensPath);
                    if (file == null)
                    {
                        notes.Add($"Surface {i}: table glass {mat} not found beside the lens or in Documents\\Zemax\\Glasscat; the surface has no glass until it is.");
                        done[mat] = _ => { };
                        continue;
                    }

                    var points = TableGlass.Read(file);
                    string name = Path.GetFileNameWithoutExtension(file).Replace(' ', '_').ToUpperInvariant();
                    string range = points.Count > 0
                        ? string.Format(inv, "{0:0.###}–{1:0.###} µm", points[0].Um, points[points.Count - 1].Um) : "";

                    if (points.Count >= TableGlass.MinSchottPoints)
                    {
                        var (c, err) = TableGlass.FitSchott(points);
                        UserGlassCatalog.AddSchottGlass(name, c, points[0].Um, points[points.Count - 1].Um,
                            $"from {Path.GetFileName(file)}, {points.Count} points, fitted with the Schott formula", glassMgr);
                        notes.Add(string.Format(inv, "Surface {0}: table glass {1} ({2} points, {3}) added to your TABLE catalog as {4}; the Schott formula fits the table to {5:0.0e0}.",
                            i, Path.GetFileName(file), points.Count, range, name, err));
                        apply = surf =>
                        {
                            surf.Material = name;
                            if (!system.GlassCatalogs.Contains(UserGlassCatalog.TableCatalog, StringComparer.OrdinalIgnoreCase))
                                system.GlassCatalogs.Add(UserGlassCatalog.TableCatalog);
                        };
                    }
                    else if (points.Count > 0)
                    {
                        var (c0, c1, c2, err) = TableGlass.FitConrady(points);
                        var model = Glass.ModelGlass.FromConrady(c0, c1, c2);
                        if (model == null)
                        {
                            notes.Add($"Surface {i}: table glass {Path.GetFileName(file)} could not be converted; the surface has no glass.");
                            done[mat] = _ => { };
                            continue;
                        }
                        var (nd, vd, dPgF) = model.Value;
                        notes.Add(string.Format(inv, "Surface {0}: table glass {1} ({2} points, {3}) is too short to fit a catalog formula to, and was made a model glass (nd {4:F6}, Vd {5:F4}, ΔPgF {6:F5}){7}.",
                            i, Path.GetFileName(file), points.Count, range, nd, vd, dPgF,
                            err < 1e-9 ? ", which passes through every point" : string.Format(inv, " that fits the table to {0:0.0e0}", err)));
                        apply = surf =>
                        {
                            surf.Material = "";
                            surf.ModelIndexEnabled = true;
                            surf.ModelNd = nd;
                            surf.ModelVd = vd;
                            surf.ModelDPgF = dPgF;
                        };
                    }
                    else
                    {
                        notes.Add($"Surface {i}: table glass {Path.GetFileName(file)} holds no wavelength–index pairs; the surface has no glass.");
                        done[mat] = _ => { };
                        continue;
                    }
                    done[mat] = apply;
                }
                apply(s);
            }
            return notes;
        }

        private static OpticalSystem ReadCore(string filePath)
        {
            var lines = ReadFileLines(filePath);
            var system = new OpticalSystem();

            system.Title = ReadTitle(lines);
            system.FieldType = ReadFieldType(lines);
            system.IsAfocal = ReadAfocalMode(lines);
            system.Aperture = ReadAperture(lines);
            system.TelecentricObjectSpace = system.Aperture.Type == ApertureType.ObjectSpaceNA
                                            && ReadTelecentricObjectSpace(lines);
            system.Wavelengths = ReadWavelengths(lines);
            system.Fields = ReadFields(lines);
            // Image-height fields are filtered once they are object fields (ConvertImageHeightFields).
            int fieldTypeCode = ReadFieldTypeCode(lines);
            if (fieldTypeCode != 2 && fieldTypeCode != 3)
                FieldValidation.FilterImportedFields(system);
            system.Surfaces = ReadSurfaces(lines);

            SetPrimaryWavelength(system, lines);
            SetRayAiming(system, lines);
            SetGlassCatalogs(system, lines);

            // FLOA "Float by Stop Size": ReadAperture marked the EPD with value
            // 0 as a sentinel. Resolve to 2 × stop-surface SemiDiameter now that
            // surfaces are parsed. If the stop has no SemiDiameter set, the
            // hardcoded 10.0 fallback below kicks in. Read() then replaces it with
            // the paraxial image of the stop, once glass is there to trace with
            // (ResolveFloatByStopSize).
            if (system.Aperture.Type == ApertureType.EPD && system.Aperture.Value == 0.0)
            {
                int floaStopIdx = system.StopSurfaceIndex;
                if (floaStopIdx > 0 && floaStopIdx < system.Surfaces.Count)
                {
                    double stopSd = system.Surfaces[floaStopIdx].SemiDiameter;
                    if (stopSd > 0)
                        system.Aperture = new Aperture(ApertureType.EPD, stopSd * 2.0);
                    else
                        system.Aperture = new Aperture(ApertureType.EPD, 10.0);
                }
                else
                {
                    system.Aperture = new Aperture(ApertureType.EPD, 10.0);
                }
            }

            // Stock-lens EPD override: if Aperture is EPD-type and the stop surface
            // has a CLAP outer radius SMALLER than the ENPD radius, the CLAP diameter
            // becomes the EPD. Vendor stock-lens .zmx files set ENPD = mechanical OD
            // (the part's full diameter), but the lens's effective optical aperture is
            // the smaller CLAP zone; launching the ENPD beam would put marginal rays
            // outside it. A CLAP larger than ENPD (a telescope primary's annulus, CLAP
            // 26 80 under ENPD 150) does not limit the beam, so ENPD stands - the
            // override used to widen such a pupil to the CLAP.
            if (system.Aperture.Type == ApertureType.EPD)
            {
                double stopClapOuter = ExtractStopClapOuter(lines, system.StopSurfaceIndex);
                if (stopClapOuter > 0 && stopClapOuter * 2.0 < system.Aperture.Value)
                    system.Aperture = new Aperture(ApertureType.EPD, stopClapOuter * 2.0);
            }

            // Stock-lens drawing convention: when the .zmx puts the stop on a
            // refractive vertex of the first element and the part has a CLAP
            // defined (single-element vendor catalog files do this), we want
            // the layout to show the lens body at its mechanical OD (MEMA)
            // with rays clipped at the smaller optical CA (CLAP). Achieved by
            // inserting a new zero-thickness dummy surface in air just ahead
            // of the lens, moving IsStop to that dummy, and setting all
            // lens-group vertices to SemiDiameter = MEMA (Fixed).
            InsertStockLensStopDummy(system);

            // Convert all distances from file lens unit to mm
            double scale = ReadLensUnitScale(lines);
            if (scale != 1.0)
                LensUnitConverter.ConvertToMm(system, scale);

            return system;
        }

        /// <summary>
        /// For stock-lens imports: if the stop sits on a refractive vertex and a
        /// CLAP/MEMA is defined on it, insert a dummy stop in air in front of the
        /// lens element group and set the lens vertices to SemiDiameter=MEMA Fixed.
        /// </summary>
        private static void InsertStockLensStopDummy(OpticalSystem system)
        {
            int stopIdx = system.StopSurfaceIndex;
            if (stopIdx <= 0 || stopIdx >= system.Surfaces.Count - 1) return;

            var stopSurf = system.Surfaces[stopIdx];
            if (string.IsNullOrEmpty(stopSurf.Material)) return; // stop already in air
            // A stop on a mirror is not a stock lens's refractive vertex: the mirror IS the stop.
            // Its material, MIRROR, is not empty, and this pass used to take it for glass - moving
            // the stop off the curved mirror to a flat dummy at its vertex, fixing the image
            // surface's semi-diameter (the "element" ended at the first air surface after it), and
            // turning ray aiming off. On a paraboloid at 0.5 degrees that moved RI by 2e-4.
            if (stopSurf.IsMirror) return;
            double clap = stopSurf.SemiDiameter > 0 ? stopSurf.SemiDiameter
                : stopSurf.ClapOuterRadius > 0 ? stopSurf.ClapOuterRadius
                : stopSurf.MechanicalSemiDiameter; // MEMA-only vendor files: no DIAM/CLAP, only MEMA
            if (clap <= 0) return;                                // no aperture info at all

            // Walk forward through the bonded element group: contiguous vertices
            // whose outgoing medium is glass (Material non-empty). The group ends
            // at the first surface with empty Material (air on the back side).
            int groupEnd = stopIdx;
            while (groupEnd < system.Surfaces.Count - 1
                   && !string.IsNullOrEmpty(system.Surfaces[groupEnd].Material))
            {
                groupEnd++;
            }
            // groupEnd is the air-side back surface of the element.

            double mema = 0.0;
            for (int i = stopIdx; i <= groupEnd; i++)
            {
                var si = system.Surfaces[i];
                double v = si.MechanicalSemiDiameter > 0 ? si.MechanicalSemiDiameter : si.ClapOuterRadius;
                if (v > mema) mema = v;
            }
            if (mema <= 0) mema = clap;
            double cap = clap > 0 ? mema / clap * 100.0 : 100.0;

            var dummy = new Surface
            {
                Type = SurfaceType.Standard,
                Radius = double.PositiveInfinity,
                Thickness = 0.0,
                Material = string.Empty,
                SemiDiameter = clap,
                SemiDiameterMode = SemiDiameterMode.Auto,
                IsStop = true,
                Comment = string.Empty
            };

            for (int i = stopIdx; i <= groupEnd; i++)
            {
                var s = system.Surfaces[i];
                s.SemiDiameter = mema;
                s.SemiDiameterMode = SemiDiameterMode.Fixed;
                s.ClearAperturePercent = cap;
                // The dummy stop now limits the beam to the CA; the element's faces clip at
                // their edge, the fixed semi-diameter, and draw there.
                s.ClapOuterRadius = 0.0;
                s.MechanicalSemiDiameter = mema;
                if (i == stopIdx) s.IsStop = false;
            }

            system.Surfaces.Insert(stopIdx, dummy);
            for (int i = 0; i < system.Surfaces.Count; i++)
                system.Surfaces[i].Index = i;

            // Stock-lens convention: real ray aiming buys nothing for a singlet
            // (or simple cemented multiplet) at a modest aperture. Some Edmund
            // vendor .zmx files ship with RAIM=Real anyway; force Off here so
            // the .lhlt convention is consistent regardless of source. Users
            // who genuinely need ray aiming can re-enable it after import.
            system.RayAiming = LensHH.Core.Enums.RayAimingMode.Off;

            // Some vendor .zmx files insert extra air-only "best-focus offset"
            // dummies between the last refractive vertex and IMG (e.g. Edmund
            // 29-094 / 29-095 plano-convex singlets; a few Thorlabs AC / LA /
            // LJ). For a stock-lens-as-building-block use the offset is noise
            // — host systems determine their own image plane. They also break
            // the engine's paraxial BFL = -y/u at surface[N-2] (which then
            // measures from the dummy, not the lens back). Collapse them into
            // the lens-back vertex's thickness.
            CollapseTrailingDummies(system);
        }

        /// <summary>
        /// Sum any air-only surfaces between the last refractive vertex and
        /// IMG into the lens-back vertex's thickness, then remove the
        /// intermediate dummies. After this runs, the IMG surface always sits
        /// directly after the lens-back air-side vertex.
        /// </summary>
        private static void CollapseTrailingDummies(OpticalSystem system)
        {
            int n = system.Surfaces.Count;
            if (n < 4) return;

            int lastGlassIdx = -1;
            for (int i = 0; i < n; i++)
            {
                // A ZEMAX model glass (GLAS ___BLANK with inline nd/Vd) carries an index but
                // no material NAME, so testing the name alone declares a real refracting
                // surface to be a dummy and collapses it away. On an aspherized achromat
                // that is the moulded aspheric layer: the asphere is lost and the image
                // ends up formed inside the layer's glass, with the focal length wrong to
                // match (Edmund 49-658 read 20.65 mm against a nominal 14 mm). The test is
                // therefore whether the surface has an INDEX, not whether it has a name.
                var s = system.Surfaces[i];
                if (!string.IsNullOrEmpty(s.Material) || (s.ModelIndexEnabled && s.ModelNd > 0.0))
                    lastGlassIdx = i;
            }
            if (lastGlassIdx < 0) return;

            int lastBackIdx = lastGlassIdx + 1;
            int imgIdx = n - 1;
            int nTrail = imgIdx - lastBackIdx - 1;
            if (nTrail <= 0) return;

            double sumT = 0.0;
            for (int i = lastBackIdx; i < imgIdx; i++)
                sumT += system.Surfaces[i].Thickness;
            system.Surfaces[lastBackIdx].Thickness = sumT;

            // Remove surfaces (lastBackIdx+1) through (imgIdx-1) in reverse so
            // indices stay valid through the loop.
            for (int i = imgIdx - 1; i >= lastBackIdx + 1; i--)
                system.Surfaces.RemoveAt(i);

            for (int i = 0; i < system.Surfaces.Count; i++)
                system.Surfaces[i].Index = i;
        }

        /// <summary>
        /// Walk the raw .zmx lines and return the CLAP outer radius written on
        /// the given stop-surface block, or 0 if no CLAP keyword appears there.
        /// Reads the file rather than the surface model, so the answer does not
        /// depend on what later passes do to the parsed surfaces.
        /// </summary>
        private static double ExtractStopClapOuter(string[] lines, int stopIndex)
        {
            int currentSurfIdx = -1;
            foreach (var rawLine in lines)
            {
                var line = rawLine.TrimStart();
                if (line.Length == 0) continue;
                var parts = SplitLine(line);
                if (parts.Length == 0) continue;
                if (parts[0] == "SURF" && parts.Length > 1 && int.TryParse(parts[1], out int idx))
                {
                    currentSurfIdx = idx;
                    continue;
                }
                if (currentSurfIdx == stopIndex
                    && parts[0] == "CLAP" && parts.Length >= 3
                    && TryParseDouble(parts[2], out double clapOuter))
                {
                    return clapOuter;
                }
            }
            return 0;
        }

        private static string[] ReadFileLines(string filePath)
        {
            // ZMX files can be UTF-16 LE or UTF-8
            byte[] bytes = File.ReadAllBytes(filePath);
            string[] lines;

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                string text = Encoding.Unicode.GetString(bytes);
                lines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            }
            else
            {
                lines = File.ReadAllLines(filePath);
            }

            // Trim leading whitespace — some exporters (e.g. Optalix) indent keywords
            for (int i = 0; i < lines.Length; i++)
                lines[i] = lines[i].TrimStart();

            return lines;
        }

        private static string ReadTitle(string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("TITL"))
                    return line.Length > 5 ? line.Substring(5).Trim() : string.Empty;
                // NAME is used by some exporters (e.g. Optalix) as an alias for TITL
                if (line.StartsWith("NOTE 1 ") || line.StartsWith("NAME "))
                {
                    int space = line.IndexOf(' ');
                    if (line.StartsWith("NOTE"))
                    {
                        // NOTE 1 <title>
                        int secondSpace = line.IndexOf(' ', space + 1);
                        return secondSpace >= 0 ? line.Substring(secondSpace + 1).Trim() : string.Empty;
                    }
                    return space >= 0 ? line.Substring(space + 1).Trim() : string.Empty;
                }
            }
            return string.Empty;
        }

        private static FieldType ReadFieldType(string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("FTYP"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 1 && int.TryParse(parts[1], out int ftype))
                    {
                        switch (ftype)
                        {
                            case 0: return FieldType.ObjectAngle;
                            case 1: return FieldType.ObjectHeight;
                            default: return FieldType.ObjectAngle;
                        }
                    }
                }
            }
            return FieldType.ObjectAngle;
        }

        private static bool ReadAfocalMode(string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("FTYP"))
                {
                    var parts = SplitLine(line);
                    // FTYP format: FTYP [0]field_type [1]telecentric [2]num_fields [3]num_wavelengths [4]? [5]? [6]afocal [7]?
                    // parts[7] corresponds to FTYP_Settings[6] (0-indexed values, 1-indexed parts due to keyword)
                    if (parts.Length > 7 && int.TryParse(parts[7], out int afocal))
                    {
                        return afocal != 0;
                    }
                }
            }
            return false;
        }

        private static Aperture ReadAperture(string[] lines)
        {
            // FLOA "Float by Stop Size" supersedes ENPD/FNUM in Zemax: the
            // pupil diameter is set from the stop surface's DIAM at runtime.
            // We return EPD=0 as a sentinel here; Read() resolves the actual
            // value after surfaces are parsed (see ResolveFloaAperture).
            foreach (var line in lines)
            {
                if (line.StartsWith("FLOA"))
                    return new Aperture(ApertureType.EPD, 0.0);
            }
            foreach (var line in lines)
            {
                if (line.StartsWith("ENPD"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 1 && TryParseDouble(parts[1], out double val))
                        return new Aperture(ApertureType.EPD, val);
                }
                else if (line.StartsWith("FNUM"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 1 && TryParseDouble(parts[1], out double val))
                        return new Aperture(ApertureType.FNumber, val);
                }
                else if (line.StartsWith("OBNA"))
                {
                    // OBNA <object-space NA> <0>. The trailing field is NOT the telecentric flag —
                    // ZEMAX carries object-space telecentric in the FTYP line's 2nd field
                    // (see ReadTelecentricObjectSpace). Aperture carries only type+value.
                    var parts = SplitLine(line);
                    if (parts.Length > 1 && TryParseDouble(parts[1], out double val))
                        return new Aperture(ApertureType.ObjectSpaceNA, val);
                }
            }
            return new Aperture(ApertureType.EPD, 10.0);
        }

        /// <summary>
        /// Reads the object-space telecentric flag from the FTYP line's 2nd field
        /// (FTYP &lt;field-type&gt; &lt;telecentric&gt; &lt;num-fields&gt; &lt;num-waves&gt; ...).
        /// Only meaningful when the aperture is Object Space NA; the caller gates on that.
        /// </summary>
        private static bool ReadTelecentricObjectSpace(string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("FTYP"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 2 && int.TryParse(parts[2], out int tele))
                        return tele != 0;
                    return false;
                }
            }
            return false;
        }

        private static List<Wavelength> ReadWavelengths(string[] lines)
        {
            // Read number of wavelengths from FTYP line (4th value, index 3)
            int numWavelengths = 0;
            foreach (var line in lines)
            {
                if (line.StartsWith("FTYP"))
                {
                    var parts = SplitLine(line);
                    // FTYP format: FTYP <field_type> <telecentric> <num_fields> <num_wavelengths> ...
                    if (parts.Length > 4 && int.TryParse(parts[4], out int nw))
                        numWavelengths = nw;
                    break;
                }
            }

            var wavelengths = new List<Wavelength>();

            // Try WAVM format first (one line per wavelength)
            foreach (var line in lines)
            {
                if (line.StartsWith("WAVM"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length >= 3)
                    {
                        if (TryParseDouble(parts[2], out double wl) && wl > 0)
                        {
                            double weight = 1.0;
                            if (parts.Length > 3)
                                TryParseDouble(parts[3], out weight);

                            wavelengths.Add(new Wavelength(wl, weight));

                            // Stop once we've read the expected number of wavelengths
                            if (numWavelengths > 0 && wavelengths.Count >= numWavelengths)
                                break;
                        }
                    }
                }
            }

            // Fallback: WAVL/WWGT format (all wavelengths on one line, used by some exporters)
            if (wavelengths.Count == 0)
            {
                var wlValues = new List<double>();
                var wlWeights = new List<double>();
                foreach (var line in lines)
                {
                    if (line.StartsWith("WAVL"))
                    {
                        var parts = SplitLine(line);
                        for (int i = 1; i < parts.Length; i++)
                            if (TryParseDouble(parts[i], out double wl) && wl > 0) wlValues.Add(wl);
                    }
                    else if (line.StartsWith("WWGT"))
                    {
                        var parts = SplitLine(line);
                        for (int i = 1; i < parts.Length; i++)
                            if (TryParseDouble(parts[i], out double wt)) wlWeights.Add(wt);
                    }
                }
                for (int i = 0; i < wlValues.Count; i++)
                {
                    double wt = i < wlWeights.Count ? wlWeights[i] : 1.0;
                    wavelengths.Add(new Wavelength(wlValues[i], wt));
                }
            }

            return wavelengths;
        }

        private static void SetPrimaryWavelength(OpticalSystem system, string[] lines)
        {
            int primaryIndex = 0;
            foreach (var line in lines)
            {
                if (line.StartsWith("PWAV"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 1 && int.TryParse(parts[1], out int idx))
                    {
                        primaryIndex = idx - 1; // ZMX is 1-indexed
                    }
                    break;
                }
            }

            if (primaryIndex >= 0 && primaryIndex < system.Wavelengths.Count)
            {
                system.Wavelengths[primaryIndex].IsPrimary = true;
            }
            else if (system.Wavelengths.Count > 0)
            {
                system.Wavelengths[0].IsPrimary = true;
            }
        }

        private static void SetRayAiming(OpticalSystem system, string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("RAIM"))
                {
                    var parts = SplitLine(line);
                    // RAIM format: RAIM <v0> <mode> <v2> <v3> <v4> <robust> ...
                    // Mode: 0=Off, 1=Paraxial, 2=Real
                    // Robust flag at index 6 (parts[6]): 1=robust
                    if (parts.Length > 2 && int.TryParse(parts[2], out int mode))
                    {
                        bool robust = parts.Length > 6
                            && int.TryParse(parts[6], out int robustFlag) && robustFlag != 0;
                        switch (mode)
                        {
                            case 1:
                            case 2:
                                system.RayAiming = robust
                                    ? Enums.RayAimingMode.Robust
                                    : Enums.RayAimingMode.Real;
                                break;
                            default:
                                system.RayAiming = Enums.RayAimingMode.Off;
                                break;
                        }
                    }
                    break;
                }
            }
        }

        private static List<Field> ReadFields(string[] lines)
        {
            var fields = new List<Field>();
            double[] yValues = new double[0];
            double[] weights = new double[0];
            int numFields = -1; // -1 = use length-based fallback

            foreach (var line in lines)
            {
                if (line.StartsWith("YFLN"))
                {
                    yValues = ParseDoubleList(line);
                }
                else if (line.StartsWith("FWGN") || line.StartsWith("FWGT"))
                {
                    weights = ParseDoubleList(line);
                }
                else if (line.StartsWith("FTYP"))
                {
                    // FTYP format: FTYP <field_type> <telecentric> <num_fields> ...
                    // ZMX always writes 12 XFLN/YFLN slots regardless of how many
                    // fields are actually defined; honor num_fields so beam
                    // expanders and other on-axis-only systems don't import as
                    // 12 zero-field copies.
                    var parts = SplitLine(line);
                    if (parts.Length > 3 && int.TryParse(parts[3], out int nf) && nf > 0)
                        numFields = nf;
                }
            }

            int limit = numFields > 0 ? Math.Min(numFields, yValues.Length) : yValues.Length;
            for (int i = 0; i < limit; i++)
            {
                double w = (i < weights.Length && weights[i] > 0) ? weights[i] : 1.0;
                fields.Add(new Field(yValues[i], w));
            }

            // Always have at least the on-axis field
            if (fields.Count == 0)
                fields.Add(new Field(0, 1.0));

            return fields;
        }

        // The .zmx records that put an aperture - something that blocks light - on a surface.
        private static readonly HashSet<string> ApertureKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CLAP", "FLAP", "OBSC", "SQAP", "SQOB", "ELAP", "ELOB", "SPID", "UDAP", "UDOB",
        };

        private static List<Surface> ReadSurfaces(string[] lines)
        {
            var surfaces = new List<Surface>();
            var surfaceBlocks = ExtractSurfaceBlocks(lines);

            var hasAperture = new List<bool>();
            foreach (var block in surfaceBlocks)
            {
                var surface = ParseSurfaceBlock(block);
                surfaces.Add(surface);
                hasAperture.Add(block.Skip(1).Any(l =>
                {
                    var p = SplitLine(l);
                    return p.Length > 0 && ApertureKeywords.Contains(p[0]);
                }));
            }

            // A flat air-to-air dummy is not a lens edge. In a .zmx file a semi-diameter blocks
            // light only through an aperture record on the surface (CLAP, FLAP, OBSC, ...); a
            // dummy's fixed DIAM and its MEMA size the drawing. LensHH clips at a Fixed semi-
            // diameter - right for a lens edge, which a stock-lens file fixes to the part - so a
            // dummy written with a fixed DIAM of 1e-6 (a Maksutov's, to hide it in the layout)
            // blocked every ray. Such a surface - flat, air on both sides, not the stop, no
            // aperture record - is imported with an Auto semi-diameter. Its MEMA, kept as the
            // mechanical semi-diameter, still hides it in the layout and never clips. Lens
            // surfaces keep the Fixed convention.
            for (int i = 1; i < surfaces.Count - 1; i++)
            {
                var s = surfaces[i];
                if (hasAperture[i] || s.IsStop || s.Type != SurfaceType.Standard || s.Curvature != 0.0
                    || s.ModelIndexEnabled || surfaces[i - 1].ModelIndexEnabled
                    || !string.IsNullOrEmpty(s.Material) || !string.IsNullOrEmpty(surfaces[i - 1].Material)
                    || (s.AsphericCoefficients != null && s.AsphericCoefficients.Any(c => c != 0.0)))
                    continue;
                if (s.SemiDiameterMode == Enums.SemiDiameterMode.Fixed)
                    s.SemiDiameterMode = Enums.SemiDiameterMode.Auto;
            }

            return surfaces;
        }

        private static List<List<string>> ExtractSurfaceBlocks(string[] lines)
        {
            var blocks = new List<List<string>>();
            List<string>? currentBlock = null;

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                if (line.StartsWith("SURF"))
                {
                    currentBlock = new List<string> { line };
                    blocks.Add(currentBlock);
                }
                else if (currentBlock != null)
                {
                    currentBlock.Add(line);
                }
            }

            return blocks;
        }

        private static Surface ParseSurfaceBlock(List<string> block)
        {
            var surface = new Surface();

            // Parse surface index from SURF line
            var surfParts = SplitLine(block[0]);
            if (surfParts.Length > 1 && int.TryParse(surfParts[1], out int idx))
                surface.Index = idx;

            // A Zernike Fringe Sag surface: an even asphere (PARM 1-8) with a Zernike departure,
            // its extra data 1 = the last term, 2 = the normalization radius, 3.. = Z1, Z2, ...
            bool fringeSag = false;
            var extra = new Dictionary<int, double>();

            foreach (var rawLine in block)
            {
                var line = rawLine.TrimStart();
                var parts = SplitLine(line);
                if (parts.Length == 0) continue;

                switch (parts[0])
                {
                    case "TYPE":
                        surface.Type = ParseSurfaceType(parts);
                        if (surface.Type == SurfaceType.Binary2) Binary2Phase.Initialize(surface);
                        fringeSag = parts.Length > 1 && parts[1].Equals("FZERNSAG", StringComparison.OrdinalIgnoreCase);
                        break;

                    case "XDAT":
                        if (parts.Length > 2 && int.TryParse(parts[1], out int xIndex) && TryParseDouble(parts[2], out double xValue))
                            extra[xIndex] = xValue;
                        break;

                    case "CURV":
                        if (parts.Length > 1 && TryParseDouble(parts[1], out double curv))
                            surface.Curvature = curv;
                        break;

                    case "DISZ":
                        if (parts.Length > 1)
                        {
                            // Accept "INFINITY" / "Infinity" / "infinity" — the
                            // .zmx format uses all caps, but tolerate any
                            // casing on read.
                            if (string.Equals(parts[1], "Infinity", StringComparison.OrdinalIgnoreCase))
                                surface.Thickness = double.PositiveInfinity;
                            else if (TryParseDouble(parts[1], out double disz))
                            {
                                // OpTaliX-exported ZMX files use 1e20 as the
                                // object-at-infinity sentinel instead of the
                                // "INFINITY" keyword. Normalize on read.
                                if (Math.Abs(disz) > 1e18)
                                    surface.Thickness = double.PositiveInfinity;
                                else
                                    surface.Thickness = disz;
                            }
                        }
                        break;

                    case "COAT":
                        // Coating by name. LensHH resolves the name to a ThinFilmDesigner design
                        // (<name>.tfd) when a polarization analysis runs.
                        if (parts.Length > 1) surface.Coating = parts[1];
                        break;

                    case "GLAS":
                        if (parts.Length > 1)
                        {
                            // Standard Zemax GLAS layout:
                            //   GLAS <name> <pickupFrom> <solveType> <nd> <Vd> <PartialDispersion> ...
                            // Most files have a real catalog name in parts[1]
                            // (e.g. "N-BK7"). OpTaliX exports use a fictitious
                            // numeric label there (e.g. "6200.6030") with the
                            // real nd/V at parts[4]/parts[5] — the engine can't
                            // resolve the label, so the surface ends up
                            // unresolved-glass. When parts[4]/parts[5] are
                            // physical nd/V, repack as a Schott-style numeric
                            // code (XXX.XXXX = (nd-1)·1000 . V·100) so the
                            // GUI's substitution pass has a deterministic
                            // signal to match against the loaded catalogs.
                            string mat = parts[1];
                            // ZEMAX model glass: name "___BLANK" with the model index
                            // parameters in parts[4..6] = Nd, Vd (Abbe), dPgF (relative
                            // partial-dispersion deviation). Import as an LT model-index
                            // surface — the index is computed from (Nd, Vd, dPgF), not a
                            // catalog lookup (GlassCatalogManager gives ModelIndexEnabled
                            // precedence over Material), so Material is left blank.
                            if (mat.Equals("___BLANK", StringComparison.OrdinalIgnoreCase) &&
                                parts.Length > 5 &&
                                TryParseDouble(parts[4], out double modelNd) &&
                                TryParseDouble(parts[5], out double modelVd))
                            {
                                surface.ModelIndexEnabled = true;
                                surface.ModelNd = modelNd;
                                surface.ModelVd = modelVd;
                                if (parts.Length > 6 && TryParseDouble(parts[6], out double modelDPgF))
                                    surface.ModelDPgF = modelDPgF;
                                surface.Material = "";
                                break;
                            }
                            // Only repack when the name token isn't already
                            // a real glass name. Treat any token that starts
                            // with a digit as a fictitious numeric label;
                            // letter-starting tokens (e.g. "N-BK7", "N-SF10",
                            // "___BLANK") are kept verbatim for the engine
                            // to resolve normally.
                            bool nameIsNumeric = mat.Length > 0 && char.IsDigit(mat[0]);
                            if (nameIsNumeric &&
                                parts.Length > 5 &&
                                TryParseDouble(parts[4], out double glasNd) &&
                                TryParseDouble(parts[5], out double glasVd) &&
                                glasNd >= 1.0 && glasNd <= 3.0 &&
                                glasVd >= 5.0 && glasVd <= 200.0)
                            {
                                int ndCode = (int)System.Math.Round((glasNd - 1.0) * 1000.0);
                                int vdCode = (int)System.Math.Round(glasVd * 100.0);
                                mat = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                    "{0:D3}.{1:D4}", ndCode, vdCode);
                            }
                            surface.Material = mat;
                            // Solve type 4 is ZEMAX's Offset solve: ΔNd and ΔVd in parts[10], parts[11].
                            if (parts.Length > 11 && parts[2] == "4"
                                && TryParseDouble(parts[10], out double dNd) && TryParseDouble(parts[11], out double dVd))
                            {
                                surface.IndexOffset = dNd;
                                surface.AbbeOffset = dVd;
                            }
                        }
                        break;

                    case "DIAM":
                        // DIAM format in OpticStudio: DIAM <value> <user_defined_flag> <x_dec> <y_dec> <display_flag> <comment>
                        // field 2 (user_defined_flag): 0 = auto (value is last-computed semi-diameter from ray trace),
                        //                              1 = user-fixed (value is user input, locked).
                        // Empirically verified against Edmund Optics vendor .zmx 2026-05-17: fixed surfaces write
                        // field 2 = 1; auto surfaces write field 2 = 0. The earlier "0..3" interpretation was wrong.
                        if (parts.Length > 1 && TryParseDouble(parts[1], out double diam))
                        {
                            int diamMode = 0;
                            if (parts.Length > 2) int.TryParse(parts[2], out diamMode);

                            if (diamMode >= 1 && diam > 0)
                            {
                                // User-fixed semi-diameter
                                surface.SemiDiameter = diam;
                                surface.SemiDiameterMode = Enums.SemiDiameterMode.Fixed;
                            }
                            else if (diam > 0)
                            {
                                // Auto: keep last-computed value as initial estimate
                                surface.SemiDiameter = diam;
                            }
                        }
                        break;

                    case "CONI":
                        if (parts.Length > 1 && TryParseDouble(parts[1], out double coni))
                            surface.Conic = coni;
                        break;

                    case "PARM":
                        // On a Zernike Fringe Sag surface PARM 9 and 10 decentre the departure; LT's has none.
                        if (fringeSag && parts.Length > 1 && int.TryParse(parts[1], out int fringeParm) && fringeParm > 8)
                            break;
                        ParseAsphericParam(surface, parts);
                        break;

                    case "STOP":
                        surface.IsStop = true;
                        break;

                    case "COMM":
                        if (parts.Length > 1)
                            surface.Comment = string.Join(" ", parts.Skip(1));
                        break;

                    case "CLAP":
                        // CLAP inner_radius outer_radius x_decenter
                        // inner_radius : central hole (annular aperture, e.g. Cassegrain primary).
                        // outer_radius : optical clear-aperture zone (the "good" optical region).
                        // A real aperture: rays beyond outer_radius are blocked.
                        // The CLAP outer is RE-EXTRACTED at end of Read() to override the
                        // system EPD aperture (see ExtractStopClapOuter).
                        if (parts.Length >= 2 && TryParseDouble(parts[1], out double clapInner))
                            surface.InnerRadius = clapInner;
                        if (parts.Length >= 3 && TryParseDouble(parts[2], out double clapOuter))
                            surface.ClapOuterRadius = clapOuter;
                        break;

                    case "MEMA":
                        // MEMA semi_diameter flag ... - the mechanical semi-diameter (lens OD / 2),
                        // auto (flag 0) or fixed. In ZEMAX it blocks no ray, fixed or not: it is the
                        // drawn edge of the part. Kept for the layout and for export only.
                        if (parts.Length >= 2 && TryParseDouble(parts[1], out double memaR) && memaR > 0)
                            surface.MechanicalSemiDiameter = memaR;
                        break;

                    case "OBSC":
                        // OBSC min_radius max_radius x_decenter
                        // Central obscuration (secondary mirror shadow)
                        if (parts.Length >= 3 && TryParseDouble(parts[2], out double obscMax))
                            surface.ObscurationRadius = obscMax;
                        break;

                    case "FLAP":
                        // FLAP min_radius max_radius x_decenter
                        // Floating aperture
                        if (parts.Length >= 3 && TryParseDouble(parts[2], out double flapMax))
                            surface.FloatingApertureRadius = flapMax;
                        break;
                }
            }

            if (fringeSag && extra.TryGetValue(2, out double normRadius) && normRadius > 0)
            {
                int last = extra.TryGetValue(1, out double maxTerm) ? (int)Math.Round(maxTerm) : ZernikeDeparture.MaxTerms;
                last = Math.Min(last, ZernikeDeparture.MaxTerms);
                var terms = Enumerable.Range(1, Math.Max(last, 0))
                    .Select(j => (j, extra.TryGetValue(j + 2, out double c) ? c : 0.0))
                    .Where(t => t.Item2 != 0.0)
                    .ToList();
                if (terms.Count > 0)
                    ZernikeDeparture.Set(surface, normRadius, terms);
            }

            if (surface.Type == SurfaceType.Binary2)
                ApplyBinary2ExtraData(surface, extra);

            return surface;
        }

        /// <summary>Binary 2 extra data: XDAT 1 = number of terms N, XDAT 2 = normalization radius,
        /// XDAT 3.. = A1, A2, ... (radians). More terms than LensHH carries is refused, not
        /// truncated: dropping terms would load a different lens without saying so.</summary>
        private static void ApplyBinary2ExtraData(Surface surface, Dictionary<int, double> extra)
        {
            int n = extra.TryGetValue(1, out double nTerms) ? (int)Math.Round(nTerms) : 0;
            // Trailing zero terms beyond MaxTerms carry no phase; only a non-zero one is a loss.
            for (int j = Binary2Phase.MaxTerms + 1; j <= n; j++)
                if (extra.TryGetValue(j + 2, out double a) && a != 0.0)
                    throw new InvalidDataException(
                        $"Surface {surface.Index}: the Binary 2 surface has {n} phase terms; LensHH supports up to {Binary2Phase.MaxTerms}.");
            n = Math.Max(0, Math.Min(n, Binary2Phase.MaxTerms));
            surface.SetSetting(Binary2Phase.TermCountSetting, n);
            if (extra.TryGetValue(2, out double normR) && normR > 0)
                surface.SetParameter(Binary2Phase.NormRadiusParameter, normR);
            for (int i = 1; i <= n; i++)
                surface.SetParameter(Binary2Phase.CoefficientParameter(i),
                    extra.TryGetValue(i + 2, out double a) ? a : 0.0);
        }

        private static SurfaceType ParseSurfaceType(string[] parts)
        {
            if (parts.Length < 2) return SurfaceType.Standard;

            switch (parts[1].ToUpperInvariant())
            {
                case "STANDARD":
                    return SurfaceType.Standard;
                case "EVENASPH":
                    return SurfaceType.EvenAsphere;
                case "PARAXIAL":
                    // Ideal thin lens: PARM 1 = focal length (mm), PARM 2 = OPD mode.
                    return SurfaceType.Paraxial;
                case "COORDBRK":
                    // Coordinate break: PARM 1-5 = Decenter X, Decenter Y, Tilt X,
                    // Tilt Y, Tilt Z; PARM 6 = Order. Maps onto Surface.Parameters[0-4]
                    // + Settings[0]. (PRO trace; the format handling is public.)
                    return SurfaceType.CoordinateBreak;
                case "BINARY_2":
                    // Binary 2 diffractive: even-asphere sag (PARM 1-8) + radial phase.
                    // PARM 0 = diffraction order; XDAT 1 = N terms, 2 = norm radius, 3.. = A_i.
                    return SurfaceType.Binary2;
                case "ABCDSURF":
                    // ABCD ray-transfer-matrix surface. ZEMAX PARM 1-8 = Ax,Bx,Cx,Dx,
                    // Ay,By,Cy,Dy; this implementation enforces x==y, so only PARM 1-4
                    // (A,B,C,D) are read → Surface.Parameters[0-3]. Fixed values only.
                    return SurfaceType.Abcd;
                default:
                    // Unsupported surface types default to Standard
                    return SurfaceType.Standard;
            }
        }

        private static void ParseAsphericParam(Surface surface, string[] parts)
        {
            // PARM index value
            if (parts.Length >= 3 && int.TryParse(parts[1], out int paramIndex))
            {
                if (TryParseDouble(parts[2], out double val))
                {
                    // Paraxial (ideal thin lens): PARM 1 = focal length (mm), PARM 2 = OPD
                    // mode (ignored — LT's ideal lens is always diffraction-limited).
                    if (surface.Type == SurfaceType.Paraxial)
                    {
                        if (paramIndex == 1) surface.FocalLength = val;
                        return;
                    }
                    // Coordinate break: PARM 1-5 (1-based) → Parameters[0-4]
                    // (DecX, DecY, TiltX, TiltY, TiltZ); PARM 6 → Order (Settings[0]).
                    if (surface.Type == SurfaceType.CoordinateBreak)
                    {
                        if (paramIndex >= 1 && paramIndex <= 5)
                            surface.SetParameter(paramIndex, val);
                        else if (paramIndex == 6)
                            surface.SetSetting(1, (int)System.Math.Round(val));
                        return;
                    }
                    // ABCD: PARM 1-4 = Ax,Bx,Cx,Dx → Parameters[0-3] (A,B,C,D). PARM 5-8
                    // = Ay,By,Cy,Dy are ignored (this implementation enforces x==y).
                    if (surface.Type == SurfaceType.Abcd)
                    {
                        if (paramIndex >= 1 && paramIndex <= 4)
                            surface.SetParameter(paramIndex, val);
                        return;
                    }
                    // Binary 2: PARM 0 = diffraction order (an integer in practice; OpticStudio
                    // stores it as a double). PARM 1-8 are the even-asphere terms (below).
                    if (surface.Type == SurfaceType.Binary2 && paramIndex == 0)
                    {
                        surface.SetSetting(Binary2Phase.OrderSetting, (int)System.Math.Round(val));
                        return;
                    }
                    // PARM 1-8 map to AsphericCoefficients[0-7]
                    int arrayIndex = paramIndex - 1;
                    if (arrayIndex >= 0 && arrayIndex < surface.AsphericCoefficients.Length)
                    {
                        surface.AsphericCoefficients[arrayIndex] = val;
                        if (surface.Type == SurfaceType.Standard && val != 0)
                            surface.Type = SurfaceType.EvenAsphere;
                    }
                }
            }
        }

        private static double[] ParseDoubleList(string line)
        {
            var parts = SplitLine(line);
            var values = new List<double>();

            for (int i = 1; i < parts.Length; i++)
            {
                if (TryParseDouble(parts[i], out double val))
                    values.Add(val);
            }

            return values.ToArray();
        }

        private static void SetGlassCatalogs(OpticalSystem system, string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("GCAT"))
                {
                    var parts = SplitLine(line);
                    for (int i = 1; i < parts.Length; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(parts[i]))
                            system.GlassCatalogs.Add(parts[i].ToUpperInvariant());
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// Read the UNIT line and return the scale factor to convert to mm.
        /// Supported units: MM (1.0), IN (25.4), CM (10.0), M (1000.0).
        /// </summary>
        private static double ReadLensUnitScale(string[] lines)
        {
            foreach (var line in lines)
            {
                if (line.StartsWith("UNIT"))
                {
                    var parts = SplitLine(line);
                    if (parts.Length > 1)
                    {
                        switch (parts[1].ToUpperInvariant())
                        {
                            case "MM": return 1.0;
                            case "IN": return 25.4;
                            case "CM": return 10.0;
                            case "M":
                            case "METER": return 1000.0;
                        }
                    }
                    break;
                }
            }
            return 1.0; // default to mm
        }

        // Unit conversion now handled by LensUnitConverter.ConvertToMm()

        private static string[] SplitLine(string line)
        {
            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool TryParseDouble(string s, out double value)
        {
            return double.TryParse(s, NumberStyles.Float | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture, out value);
        }
    }
}
