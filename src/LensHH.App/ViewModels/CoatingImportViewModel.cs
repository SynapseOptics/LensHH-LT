using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using LensHH.App.Session;
using LensHH.Core.IO;

namespace LensHH.App.ViewModels;

/// <summary>One coating of the file, as a row of the import list.</summary>
public partial class CoatingImportRow : ObservableObject
{
    public CoatingImportRow(CoatingFileEntry entry)
    {
        Entry = entry;
        _selected = entry.CanImport;
    }

    public CoatingFileEntry Entry { get; }
    public string Name => Entry.Name;
    public bool CanImport => Entry.CanImport;

    public Avalonia.Media.IBrush DetailBrush => Entry.CanImport
        ? Avalonia.Media.Brushes.Black : new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#A0A0A0"));

    public string Detail => Entry.CanImport
        ? $"{Entry.Layers} layer{(Entry.Layers == 1 ? "" : "s")}"
          + (Entry.UsesWaves
              ? Entry.ReferenceNm is double r
                  ? $", in waves at {r.ToString("0.###", CultureInfo.InvariantCulture)} nm (from the file)"
                  : ", in waves"
              : ", in µm")
        : Entry.Problem!;

    [ObservableProperty] private bool _selected;
}

/// <summary>
/// Polarization > Import Coating File: reads a Zemax coating file (COATING.DAT format) and writes
/// each chosen layer-stack coating as a .tfd in the user's coating folder, where the Coating tab
/// of Surface Properties lists it. The lens is not changed.
/// </summary>
public partial class CoatingImportViewModel : ObservableObject
{
    private readonly GuiSession _session;

    public CoatingImportViewModel(GuiSession session)
    {
        _session = session;
        var system = session.System;
        double primaryUm = system.Wavelengths.Count > 0
            ? system.Wavelengths[Math.Clamp(system.PrimaryWavelengthIndex, 0, system.Wavelengths.Count - 1)].Value
            : 0.55;
        _referenceNm = Math.Round(primaryUm * 1000.0, 4).ToString("0.####", CultureInfo.InvariantCulture);
    }

    public ObservableCollection<CoatingImportRow> Rows { get; } = new();

    [ObservableProperty] private string _filePath = string.Empty;

    /// <summary>Waves are counted at this wavelength (nm) when the file does not give one. The
    /// default is the lens's primary wavelength.</summary>
    [ObservableProperty] private string _referenceNm;

    [ObservableProperty] private bool _useFileReference = true;
    [ObservableProperty] private bool _overwrite;
    [ObservableProperty] private string _log = string.Empty;

    /// <summary>Names imported in this session of the dialog.</summary>
    public int ImportedCount { get; private set; }

    public string DestinationFolder => CoatingFolders.UserFolder;

    public bool HasRows => Rows.Count > 0;

    public void Load(string path)
    {
        FilePath = path;
        Rows.Clear();
        try
        {
            foreach (var e in CoatingFileImport.List(path)) Rows.Add(new CoatingImportRow(e));
            int ok = Rows.Count(r => r.CanImport);
            Log = Rows.Count == 0
                ? "The file has no coatings."
                : $"{Rows.Count} coating{(Rows.Count == 1 ? "" : "s")} in the file, {ok} of them layer stacks that can be imported.";
        }
        catch (Exception ex)
        {
            Log = $"Could not read {path}: {ex.Message}";
        }
        OnPropertyChanged(nameof(HasRows));
    }

    public void SelectAll(bool on)
    {
        foreach (var r in Rows.Where(r => r.CanImport)) r.Selected = on;
    }

    public void Import()
    {
        var chosen = Rows.Where(r => r.CanImport && r.Selected).ToList();
        if (chosen.Count == 0) { Log = "Tick the coatings to import first."; return; }

        double? refNm = null;
        if (double.TryParse(ReferenceNm, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0) refNm = v;
        if (refNm == null && chosen.Any(r => r.Entry.UsesWaves && !(UseFileReference && r.Entry.ReferenceNm != null)))
        {
            Log = "Some of these coatings give thicknesses in waves: enter the wavelength (nm) to count them at.";
            return;
        }

        var sb = new StringBuilder();
        int done = 0;
        foreach (var r in chosen)
        {
            var res = CoatingFileImport.Import(FilePath, r.Name, DestinationFolder, refNm, UseFileReference,
                                               overwrite: Overwrite);
            if (res.Ok)
            {
                done++;
                sb.AppendLine($"✓ {res.Name}: {res.Layers} layer{(res.Layers == 1 ? "" : "s")} "
                              + $"({string.Join(", ", res.ThicknessNm.Select(t => t.ToString("0.##", CultureInfo.InvariantCulture)))} nm)");
                foreach (var n in res.Notes) sb.AppendLine("    " + n);
            }
            else if (res.AlreadyExists)
                sb.AppendLine($"✗ {r.Name}: {res.Name}.tfd already exists; tick Replace existing to overwrite it.");
            else
                sb.AppendLine($"✗ {r.Name}: {res.Error}");
        }
        ImportedCount += done;
        sb.AppendLine();
        sb.AppendLine(done == 0
            ? "Nothing was imported."
            : $"{done} coating{(done == 1 ? "" : "s")} written to {DestinationFolder}. "
              + "Choose them on the Coating tab of a surface's Properties.");
        Log = sb.ToString();
    }
}
