using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using LensHH.Core.MeritFunction;
using LensHH.Core.Models;

namespace LensHH.Core.IO
{
    public static class LhltWriter
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            // Skip only true nulls (e.g. nullable Minimum/Maximum), NOT
            // type-default values. WhenWritingDefault was previously used
            // here and dropped any property equal to its CLR default — so
            // an operand explicitly set to Weight=0 would round-trip back
            // to Weight=1 (the property's init value) on reload, silently
            // re-enabling operands the user had disabled.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Converters = { new JsonStringEnumConverter() }
        };

        public static void Write(OpticalSystem system, string path,
            MeritFunction.MeritFunction? meritFunction = null)
        {
            var file = ToLhltFile(system, meritFunction);
            var json = JsonSerializer.Serialize(file, JsonOptions);
            File.WriteAllText(path, json);
        }

        public static LhltFile ToLhltFile(OpticalSystem system,
            MeritFunction.MeritFunction? meritFunction = null)
        {
            var file = new LhltFile
            {
                Title = system.Title,
                Notes = system.Notes ?? string.Empty,
                Designer = system.Designer ?? string.Empty,
                Aperture = new LhltAperture
                {
                    Type = system.Aperture.Type,
                    Value = system.Aperture.Value
                },
                FieldType = system.FieldType,
                RayAiming = system.RayAiming,
                IsAfocal = system.IsAfocal,
                BoundHandling = system.BoundHandling,
                TelecentricObjectSpace = system.TelecentricObjectSpace,
                PenalizeVignetting = system.PenalizeVignetting,
                GlassMapCatalog = string.IsNullOrWhiteSpace(system.GlassMapCatalog) ? null : system.GlassMapCatalog,
                SemiDiameterSolve = system.SemiDiameterSolve,
                UseAutomaticVignettingFactors = system.UseAutomaticVignettingFactors,
                GlassCatalogs = system.GlassCatalogs
            };

            // Surfaces
            foreach (var s in system.Surfaces)
            {
                var ls = new LhltSurface
                {
                    Index = s.Index,
                    Type = s.Type,
                    Comment = s.Comment,
                    Radius = s.Radius,
                    Thickness = s.Thickness,
                    Material = s.Material,
                    SemiDiameter = s.SemiDiameter,
                    SemiDiameterMode = s.SemiDiameterMode,
                    ClearAperturePercent = s.ClearAperturePercent,
                    Conic = s.Conic,
                    IsStop = s.IsStop,
                    InnerRadius = s.InnerRadius,
                    ObscurationRadius = s.ObscurationRadius,
                    FloatingApertureRadius = s.FloatingApertureRadius,
                    Coating = string.IsNullOrEmpty(s.Coating) ? null : s.Coating,
                    CoatingReversed = s.CoatingReversed ? true : (bool?)null,
                    ClapOuterRadius = s.ClapOuterRadius > 0 ? s.ClapOuterRadius : (double?)null,
                    MechanicalSemiDiameter = s.MechanicalSemiDiameter > 0 ? s.MechanicalSemiDiameter : (double?)null,
                    CurvatureVariable = s.CurvatureVariable,
                    ThicknessVariable = s.ThicknessVariable,
                    ConicVariable = s.ConicVariable,
                    HasMarginalRaySolve = s.HasMarginalRaySolve,
                    CurvatureMin = s.CurvatureMin,
                    CurvatureMax = s.CurvatureMax,
                    ThicknessMin = s.ThicknessMin,
                    ThicknessMax = s.ThicknessMax,
                    ConicMin = s.ConicMin,
                    ConicMax = s.ConicMax,
                    SemiDiameterVariable = s.SemiDiameterVariable,
                    ClearAperturePercentVariable = s.ClearAperturePercentVariable,
                    SemiDiameterMin = s.SemiDiameterMin,
                    SemiDiameterMax = s.SemiDiameterMax,
                    ClearAperturePercentMin = s.ClearAperturePercentMin,
                    ClearAperturePercentMax = s.ClearAperturePercentMax,
                    ModelIndexEnabled = s.ModelIndexEnabled,
                    ModelNd = s.ModelNd, ModelVd = s.ModelVd, ModelDPgF = s.ModelDPgF,
                    ModelNdVariable = s.ModelNdVariable, ModelVdVariable = s.ModelVdVariable,
                    ModelDPgFVariable = s.ModelDPgFVariable,
                    ModelNdMin = s.ModelNdMin, ModelNdMax = s.ModelNdMax,
                    ModelVdMin = s.ModelVdMin, ModelVdMax = s.ModelVdMax,
                    ModelDPgFMin = s.ModelDPgFMin, ModelDPgFMax = s.ModelDPgFMax,
                    IndexOffset = s.IndexOffset != 0 ? s.IndexOffset : null,
                    AbbeOffset = s.AbbeOffset != 0 ? s.AbbeOffset : null,
                    FocalLength = s.FocalLength, FocalLengthVariable = s.FocalLengthVariable,
                    FocalPowerMin = s.FocalPowerMin, FocalPowerMax = s.FocalPowerMax
                };

                // Only write aspheric data if non-trivial
                if (s.AsphericCoefficients != null && s.AsphericCoefficients.Any(c => c != 0))
                    ls.AsphericCoefficients = (double[])s.AsphericCoefficients.Clone();

                if (s.AsphericVariable != null && s.AsphericVariable.Any(v => v))
                    ls.AsphericVariable = (bool[])s.AsphericVariable.Clone();

                if (s.AsphericMin != null && s.AsphericMin.Any(v => v.HasValue))
                    ls.AsphericMin = (double?[])s.AsphericMin.Clone();

                if (s.AsphericMax != null && s.AsphericMax.Any(v => v.HasValue))
                    ls.AsphericMax = (double?[])s.AsphericMax.Clone();

                // Generic indexed parameters — only written when actually used
                // (keeps standard-surface files clean).
                if (s.Parameters != null && s.Parameters.Any(p => p != 0))
                    ls.Parameters = (double[])s.Parameters.Clone();
                if (s.Settings != null && s.Settings.Any(v => v != 0))
                    ls.Settings = (int[])s.Settings.Clone();
                if (s.ParameterVariable != null && s.ParameterVariable.Any(v => v))
                    ls.ParameterVariable = (bool[])s.ParameterVariable.Clone();
                if (s.ParameterMin != null && s.ParameterMin.Any(v => v.HasValue))
                    ls.ParameterMin = (double?[])s.ParameterMin.Clone();
                if (s.ParameterMax != null && s.ParameterMax.Any(v => v.HasValue))
                    ls.ParameterMax = (double?[])s.ParameterMax.Clone();

                file.Surfaces.Add(ls);
            }

            // Wavelengths
            foreach (var w in system.Wavelengths)
            {
                file.Wavelengths.Add(new LhltWavelength
                {
                    Value = w.Value,
                    Weight = w.Weight,
                    IsPrimary = w.IsPrimary
                });
            }

            // Fields
            foreach (var f in system.Fields)
            {
                file.Fields.Add(new LhltField
                {
                    Y = f.Y,
                    Weight = f.Weight,
                    Variable = f.Variable,
                    Min = f.Min,
                    Max = f.Max
                });
            }

            // Pickups
            foreach (var p in system.Pickups)
            {
                file.Pickups.Add(new LhltPickup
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
            if (system.GlassSubstitutions.Count > 0)
            {
                file.GlassSubstitutions = new List<LhltGlassSubstitution>();
                foreach (var gs in system.GlassSubstitutions)
                {
                    file.GlassSubstitutions.Add(new LhltGlassSubstitution
                    {
                        SurfaceIndex = gs.SurfaceIndex,
                        Substitute = gs.Substitute,
                        CatalogName = gs.CatalogName
                    });
                }
            }

            // Merit function
            if (meritFunction != null && meritFunction.Operands.Count > 0)
            {
                file.MeritFunction = new LhltMeritFunction();
                foreach (var op in meritFunction.Operands)
                {
                    file.MeritFunction.Operands.Add(new LhltOperand
                    {
                        Type = op.Type,
                        Target = op.Target,
                        Weight = op.Weight,
                        Minimum = op.Minimum,
                        Maximum = op.Maximum,
                        OpCode = op.OpCode,
                        ConfigurationNo = op.ConfigurationNo,
                        SurfaceIndex = op.SurfaceIndex,
                        WaveIndex = op.WaveIndex,
                        Hx = op.Hx,
                        Hy = op.Hy,
                        Px = op.Px,
                        Py = op.Py,
                        Rings = op.Rings,
                        Arms = op.Arms,
                        GridSize = op.GridSize,
                        OperandNo = op.OperandNo,
                        OperandNo2 = op.OperandNo2,
                        Factor = op.Factor,
                        Surface1 = op.Surface1,
                        Surface2 = op.Surface2
                    });
                }
            }

            // Multi-configuration (MCE) is an advanced-edition feature — the shared .lhlt
            // format is single-config. The advanced edition serializes configurations separately.

            return file;
        }
    }
}
