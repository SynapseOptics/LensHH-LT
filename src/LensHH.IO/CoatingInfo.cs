using System;
using System.Linq;
using LensHH.Core.Enums;
using LensHH.Core.Models;
using LensHH.Core.Polarization;

namespace LensHH.Core.IO;

/// <summary>
/// What a surface's coating resolves to and which way round the polarization trace puts it,
/// in words, for the Coating tab of Surface Properties, the Coating column of the Lens
/// Data Editor, and the MCP coating tools.
/// </summary>
/// <remarks>
/// The orientation rule is the polarization trace's: on a refracting surface the stack's
/// substrate side goes against the glass, so on a glass-to-air face the light meets the last
/// layer first, with no setting needed. Between two glasses, or two airs, layer 1 faces the
/// medium in front of the surface. On a mirror, layer 1 faces the light. "Reverse the layer
/// order" turns the result round. Mirrors and Coordinate Break / Paraxial / ABCD surfaces
/// carry the medium in front of them through.
/// </remarks>
public sealed class CoatingInfo
{
    /// <summary>The coating name, trimmed; empty for none.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Where the name resolves, or why it does not.</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>Which layer faces which medium; empty when there is nothing to say.</summary>
    public string Orientation { get; private set; } = string.Empty;

    /// <summary>A setting that is probably a mistake; empty when none.</summary>
    public string Warning { get; private set; } = string.Empty;

    /// <summary>The surface names a coating that cannot be found or read.</summary>
    public bool IsMissing { get; private set; }

    /// <summary>The surface names a coating the trace does not use here (object, image,
    /// Coordinate Break, Paraxial, ABCD).</summary>
    public bool IsIgnored { get; private set; }

    public bool HasCoating => Name.Length > 0;

    /// <summary>The text of the Coating column: the name, with "(reversed)" when the layer
    /// order is reversed.</summary>
    public string ColumnText => !HasCoating ? string.Empty
        : Name + (_reversedFlag ? " (reversed)" : string.Empty);

    /// <summary>Status, orientation and warning on separate lines, for a tooltip.</summary>
    public string Summary => string.Join(Environment.NewLine + Environment.NewLine,
        new[] { Status, Orientation, Warning }.Where(t => t.Length > 0));

    private bool _reversedFlag;

    public static string? LensFolder(string? filePath) =>
        string.IsNullOrEmpty(filePath) ? null : System.IO.Path.GetDirectoryName(filePath);

    public static CoatingInfo Describe(OpticalSystem system, Surface surface, string? lensFolder)
    {
        var name = (surface.Coating ?? string.Empty).Trim();
        if (name.Length == 0)
            return new CoatingInfo { Status = "Uncoated: bare Fresnel interface." };

        int i = surface.Index;
        int last = system.Surfaces.Count - 1;
        bool ignored = i <= 0 || i >= last || IsBlackBox(surface);
        if (ignored)
            return new CoatingInfo
            {
                Name = name, _reversedFlag = surface.CoatingReversed, IsIgnored = true,
                Status = $"{name}: not used. The polarization trace applies coatings only to refracting and mirror surfaces, not to the object, the image, or a Coordinate Break, Paraxial or ABCD surface.",
            };

        if (CoatingLibrary.IsBuiltIn(name))
            return new CoatingInfo
            {
                Name = name, _reversedFlag = surface.CoatingReversed,
                Status = name.ToUpperInvariant() == CoatingLibrary.Ideal
                    ? "IDEAL: every ray passes (or, on a mirror, reflects) with no loss and no phase change."
                    : "ABSORB: every ray is stopped.",
            };

        var file = CoatingLibrary.FindFile(name, lensFolder);
        if (file == null)
            return new CoatingInfo
            {
                Name = name, _reversedFlag = surface.CoatingReversed, IsMissing = true,
                Status = $"Not found: {name}.tfd is not in the lens folder, {LensHH.Core.IO.CoatingFolders.UserFolder}, or the coatings shipped with LensHH-LT.",
            };

        TfdCoating c;
        try { c = CoatingLibrary.Resolve(name, lensFolder); }
        catch (Exception ex)
        {
            return new CoatingInfo
            {
                Name = name, _reversedFlag = surface.CoatingReversed, IsMissing = true,
                Status = $"Cannot read {file}: {ex.Message}",
            };
        }

        string status = $"{c.Layers.Count} layer(s), from {file}";
        if (c.Layers.Count == 0)
            return new CoatingInfo { Name = name, _reversedFlag = surface.CoatingReversed, Status = status };

        int n = c.Layers.Count;
        string first = LayerMaterial(c, 0), lastLayer = LayerMaterial(c, n - 1);
        string layer1 = $"layer 1 ({first})", layerN = $"layer {n} ({lastLayer})";
        bool rev = surface.CoatingReversed;

        string orientation, warning = string.Empty;
        if (surface.IsMirror)
        {
            orientation = n == 1
                ? $"One layer ({first}), on the mirror."
                : rev
                    ? $"Reversed: {layerN} faces the incoming light; {layer1} is against the mirror."
                    : $"Layer 1 ({first}) faces the incoming light; {layerN} is against the mirror.";
        }
        else
        {
            string before = MediumName(system, i - 1), after = MediumName(system, i);
            bool glassBefore = !IsAir(system, i - 1), glassAfter = !IsAir(system, i);
            // The side layer 1 faces, with the setting applied.
            bool autoFlip = glassBefore && !glassAfter;      // glass-to-air face
            bool layer1Before = !(autoFlip ^ rev);
            string l1Side = layer1Before ? $"the {before} in front of the surface" : $"the {after} behind it";
            string lnSide = layer1Before ? $"the {after} behind it" : $"the {before} in front of the surface";
            if (n == 1)
                orientation = $"One layer ({first}), between the {before} in front of the surface and the {after} behind it. A single layer is the same either way round.";
            else
            {
                orientation = $"Layer 1 ({first}) faces {l1Side}; {layerN} faces {lnSide}.";
                if (autoFlip && !rev)
                    orientation += " On a glass-to-air face LensHH-LT turns the stack round by itself, so the coating sits on the glass as it was designed: leave Reverse off.";
            }

            if (rev && n > 1 && glassBefore != glassAfter)
                warning = "Check this: with Reverse on, the stack's substrate side faces the air instead of the glass. "
                        + "A coating designed in air on glass is already the right way round on both faces of a lens, "
                        + "so Reverse is needed only if the .tfd lists its layers from the glass outward, or for a coating deliberately deposited the other way round.";
        }

        return new CoatingInfo
        {
            Name = name, _reversedFlag = rev, Status = status, Orientation = orientation, Warning = warning,
        };
    }

    private static string LayerMaterial(TfdCoating c, int k)
    {
        int m = c.Layers[k].Material;
        return m >= 0 && m < c.Materials.Count && !string.IsNullOrWhiteSpace(c.Materials[m].Name)
            ? c.Materials[m].Name : $"material {m + 1}";
    }

    private static bool IsBlackBox(Surface s) =>
        s.Type == SurfaceType.CoordinateBreak || s.Type == SurfaceType.Paraxial || s.Type == SurfaceType.Abcd;

    /// <summary>The surface whose Material is the medium after surface j.</summary>
    private static int MediumOwner(OpticalSystem system, int j)
    {
        while (j > 0 && (system.Surfaces[j].IsMirror || IsBlackBox(system.Surfaces[j]))) j--;
        return j;
    }

    private static bool IsAir(OpticalSystem system, int j)
    {
        if (j < 0) return true;
        var s = system.Surfaces[MediumOwner(system, j)];
        if (s.ModelIndexEnabled) return false;
        return string.IsNullOrEmpty(s.Material) || s.Material.Equals("AIR", StringComparison.OrdinalIgnoreCase)
            || s.Material.Equals("MIRROR", StringComparison.OrdinalIgnoreCase);
    }

    private static string MediumName(OpticalSystem system, int j)
    {
        if (IsAir(system, j)) return "air";
        var s = system.Surfaces[MediumOwner(system, j)];
        return s.ModelIndexEnabled ? "model glass" : $"glass ({s.Material})";
    }
}
