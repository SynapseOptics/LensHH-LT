using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using LensHH.Core.Enums;
using LensHH.Core.MeritFunction;
using LensHH.Core.Models;

namespace LensHH.Core.IO
{
    public static class LhltReader
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() },
            PropertyNameCaseInsensitive = true
        };

        public static LhltReadResult Read(string path)
        {
            var json = File.ReadAllText(path);
            json = MigrateJson(json);
            var file = JsonSerializer.Deserialize<LhltFile>(json, JsonOptions);
            if (file == null)
                throw new InvalidOperationException("Failed to deserialize LHLT file.");

            return FromLhltFile(file);
        }

        /// <summary>
        /// Migrate JSON before deserialization. Currently only handles the
        /// removed Paraxial ray-aiming mode → Off rewrite. The earlier
        /// operand-name table (EFFL→EFL, MAX_CV→CV, etc.) was dropped on
        /// 2026-05-04 because no in-the-wild .lhlt files use those names.
        /// </summary>
        private static string MigrateJson(string json)
        {
            // Ray aiming: the old "Paraxial" mode was removed → map to Off.
            // Scope the rewrite to the RayAiming property ONLY — a blanket
            // replace of "Paraxial" would also corrupt the SurfaceType.Paraxial
            // (ideal thin lens) surface value added in 1.0.140, which serializes
            // as "Type": "Paraxial" and must round-trip intact.
            json = System.Text.RegularExpressions.Regex.Replace(
                json, "(\"RayAiming\"\\s*:\\s*)\"Paraxial\"", "$1\"Off\"");
            return json;
        }

        public static LhltReadResult FromLhltFile(LhltFile file)
        {
            var system = new OpticalSystem
            {
                Title = file.Title,
                Notes = file.Notes ?? string.Empty,
                Designer = file.Designer ?? string.Empty,
                Aperture = new Aperture(file.Aperture.Type, file.Aperture.Value),
                FieldType = file.FieldType,
                RayAiming = file.RayAiming,
                IsAfocal = file.IsAfocal,
                BoundHandling = file.BoundHandling,
                TelecentricObjectSpace = file.TelecentricObjectSpace,
                PenalizeVignetting = file.PenalizeVignetting,
                GlassMapCatalog = file.GlassMapCatalog ?? "",
                SemiDiameterSolve = file.SemiDiameterSolve,
                UseAutomaticVignettingFactors = file.UseAutomaticVignettingFactors,
                GlassCatalogs = file.GlassCatalogs ?? new System.Collections.Generic.List<string>()
            };

            // Surfaces
            foreach (var ls in file.Surfaces)
            {
                var s = new Surface
                {
                    Index = ls.Index,
                    Type = ls.Type,
                    Comment = ls.Comment ?? string.Empty,
                    Radius = ls.Radius,
                    // Legacy .lhlt files (and any written before importers
                    // normalized 1e20) store the object-at-infinity sentinel
                    // numerically. Normalize on read so the engine sees
                    // double.PositiveInfinity.
                    Thickness = Math.Abs(ls.Thickness) > 1e18 ? double.PositiveInfinity : ls.Thickness,
                    Material = ls.Material ?? string.Empty,
                    SemiDiameter = ls.SemiDiameter,
                    SemiDiameterMode = ls.SemiDiameterMode,
                    ClearAperturePercent = ls.ClearAperturePercent > 0 ? ls.ClearAperturePercent : 100.0,
                    Conic = ls.Conic,
                    IsStop = ls.IsStop,
                    InnerRadius = ls.InnerRadius,
                    ObscurationRadius = ls.ObscurationRadius,
                    FloatingApertureRadius = ls.FloatingApertureRadius,
                    Coating = ls.Coating ?? string.Empty,
                    CoatingReversed = ls.CoatingReversed ?? false,
                    ClapOuterRadius = ls.ClapOuterRadius ?? 0.0,
                    MechanicalSemiDiameter = ls.MechanicalSemiDiameter ?? 0.0,
                    CurvatureVariable = ls.CurvatureVariable,
                    ThicknessVariable = ls.ThicknessVariable,
                    ConicVariable = ls.ConicVariable,
                    HasMarginalRaySolve = ls.HasMarginalRaySolve,
                    CurvatureMin = ls.CurvatureMin,
                    CurvatureMax = ls.CurvatureMax,
                    ThicknessMin = ls.ThicknessMin,
                    ThicknessMax = ls.ThicknessMax,
                    ConicMin = ls.ConicMin,
                    ConicMax = ls.ConicMax,
                    SemiDiameterVariable = ls.SemiDiameterVariable,
                    ClearAperturePercentVariable = ls.ClearAperturePercentVariable,
                    SemiDiameterMin = ls.SemiDiameterMin,
                    SemiDiameterMax = ls.SemiDiameterMax,
                    ClearAperturePercentMin = ls.ClearAperturePercentMin,
                    ClearAperturePercentMax = ls.ClearAperturePercentMax,
                    ModelIndexEnabled = ls.ModelIndexEnabled,
                    ModelNd = ls.ModelNd, ModelVd = ls.ModelVd, ModelDPgF = ls.ModelDPgF,
                    ModelNdVariable = ls.ModelNdVariable, ModelVdVariable = ls.ModelVdVariable,
                    ModelDPgFVariable = ls.ModelDPgFVariable,
                    ModelNdMin = ls.ModelNdMin, ModelNdMax = ls.ModelNdMax,
                    ModelVdMin = ls.ModelVdMin, ModelVdMax = ls.ModelVdMax,
                    ModelDPgFMin = ls.ModelDPgFMin, ModelDPgFMax = ls.ModelDPgFMax,
                    IndexOffset = ls.IndexOffset ?? 0, AbbeOffset = ls.AbbeOffset ?? 0,
                    FocalLength = ls.FocalLength, FocalLengthVariable = ls.FocalLengthVariable,
                    FocalPowerMin = ls.FocalPowerMin, FocalPowerMax = ls.FocalPowerMax
                };

                if (ls.AsphericCoefficients != null)
                {
                    int len = Math.Min(ls.AsphericCoefficients.Length, s.AsphericCoefficients.Length);
                    Array.Copy(ls.AsphericCoefficients, s.AsphericCoefficients, len);
                }

                if (ls.AsphericVariable != null)
                {
                    int len = Math.Min(ls.AsphericVariable.Length, s.AsphericVariable.Length);
                    Array.Copy(ls.AsphericVariable, s.AsphericVariable, len);
                }

                if (ls.AsphericMin != null)
                {
                    int len = Math.Min(ls.AsphericMin.Length, s.AsphericMin.Length);
                    Array.Copy(ls.AsphericMin, s.AsphericMin, len);
                }

                if (ls.AsphericMax != null)
                {
                    int len = Math.Min(ls.AsphericMax.Length, s.AsphericMax.Length);
                    Array.Copy(ls.AsphericMax, s.AsphericMax, len);
                }

                // Generic indexed parameters (PRO surface types). Length-clamped so a
                // file authored with a different MaxParameters can't overrun the arrays.
                if (ls.Parameters != null)
                    Array.Copy(ls.Parameters, s.Parameters, Math.Min(ls.Parameters.Length, s.Parameters.Length));
                if (ls.Settings != null)
                    Array.Copy(ls.Settings, s.Settings, Math.Min(ls.Settings.Length, s.Settings.Length));
                if (ls.ParameterVariable != null)
                    Array.Copy(ls.ParameterVariable, s.ParameterVariable, Math.Min(ls.ParameterVariable.Length, s.ParameterVariable.Length));
                if (ls.ParameterMin != null)
                    Array.Copy(ls.ParameterMin, s.ParameterMin, Math.Min(ls.ParameterMin.Length, s.ParameterMin.Length));
                if (ls.ParameterMax != null)
                    Array.Copy(ls.ParameterMax, s.ParameterMax, Math.Min(ls.ParameterMax.Length, s.ParameterMax.Length));

                // ABCD / Paraxial / Coordinate Break are index-transparent black boxes with no
                // refractive medium. A glass name left over from a Standard->ABCD conversion (older
                // files) is invalid: it would (wrongly) make the medium after the surface glass —
                // corrupting the index array AND counting the surface as glass in CTG/DTRG/Glass-
                // Substitution. Normalize it away on load so the loaded system is self-consistent.
                if (s.Type is LensHH.Core.Enums.SurfaceType.Abcd
                    or LensHH.Core.Enums.SurfaceType.Paraxial
                    or LensHH.Core.Enums.SurfaceType.CoordinateBreak)
                {
                    s.Material = string.Empty;
                    s.ModelIndexEnabled = false;
                }

                // A Binary 2 with no usable radius or term count would trace with no phase at all,
                // a different lens than the file describes: refuse it rather than load it quietly.
                if (s.Type == LensHH.Core.Enums.SurfaceType.Binary2)
                {
                    s.Index = system.Surfaces.Count;
                    if (Binary2Phase.Problem(s) is string problem) throw new InvalidDataException(problem);
                }

                system.Surfaces.Add(s);
            }

            // Wavelengths
            foreach (var w in file.Wavelengths)
            {
                system.Wavelengths.Add(new Wavelength(w.Value, w.Weight, w.IsPrimary));
            }

            // Fields
            foreach (var f in file.Fields)
            {
                system.Fields.Add(new Field(f.Y, f.Weight)
                {
                    Variable = f.Variable,
                    Min = f.Min,
                    Max = f.Max
                });
            }
            FieldValidation.FilterImportedFields(system);

            // Pickups
            foreach (var p in file.Pickups)
            {
                system.Pickups.Add(new Pickup
                {
                    TargetSurfaceIndex = p.TargetSurfaceIndex,
                    Parameter = p.Parameter,
                    SourceSurfaceIndex = p.SourceSurfaceIndex,
                    SourceConfigurationIndex = p.SourceConfigurationIndex,
                    ScaleFactor = p.ScaleFactor,
                    Offset = p.Offset,
                    ParameterIndex = p.ParameterIndex
                });
            }

            // Glass substitution settings
            if (file.GlassSubstitutions != null)
            {
                foreach (var gs in file.GlassSubstitutions)
                {
                    system.GlassSubstitutions.Add(new GlassSubstitutionSetting
                    {
                        SurfaceIndex = gs.SurfaceIndex,
                        Substitute = gs.Substitute,
                        CatalogName = gs.CatalogName ?? string.Empty
                    });
                }
            }

            // Merit function
            MeritFunction.MeritFunction? meritFunction = null;
            if (file.MeritFunction != null && file.MeritFunction.Operands.Count > 0)
            {
                meritFunction = new MeritFunction.MeritFunction();
                foreach (var lo in file.MeritFunction.Operands)
                {
                    meritFunction.AddOperand(new Operand
                    {
                        Type = lo.Type,
                        Target = lo.Target,
                        Weight = lo.Weight,
                        Minimum = lo.Minimum,
                        Maximum = lo.Maximum,
                        OpCode = lo.OpCode,
                        ConfigurationNo = lo.ConfigurationNo,
                        SurfaceIndex = lo.SurfaceIndex,
                        WaveIndex = lo.WaveIndex,
                        Hx = lo.Hx,
                        Hy = lo.Hy,
                        Px = lo.Px,
                        Py = lo.Py,
                        Rings = lo.Rings,
                        Arms = lo.Arms,
                        GridSize = lo.GridSize,
                        OperandNo = lo.OperandNo,
                        OperandNo2 = lo.OperandNo2,
                        Factor = lo.Factor,
                        Surface1 = lo.Surface1,
                        Surface2 = lo.Surface2
                    });
                }
            }

            // Multi-configuration (MCE) is a PRO feature — the shared .lhlt format is
            // single-config. Any config block from a PRO/legacy file is ignored on load.

            return new LhltReadResult
            {
                System = system,
                MeritFunction = meritFunction
            };
        }
    }

    public class LhltReadResult
    {
        public OpticalSystem System { get; set; } = null!;
        public MeritFunction.MeritFunction? MeritFunction { get; set; }
    }
}
