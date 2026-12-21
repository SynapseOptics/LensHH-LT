using System;
using System.IO;
using System.Linq;
using System.Text;
using LensHH.Core.IO;
using LensHH.Core.Polarization;
using Xunit;

namespace LensHH.API.Tests
{
    // CoatingFileImport (1.0.166): layer-stack coatings from a Zemax coating file (COATING.DAT
    // format) written as .tfd designs, read back by the engine's TfdCoating as a surface would.
    public class CoatingFileImportTests : IDisposable
    {
        private static readonly string[] Fixture =
        {
            "! A small coating file: CRLF, UTF-16, padded names, waves and µm, things import refuses",
            "",
            "MATE MGF2",
            ".400 1.38 0",
            ".700 1.375 0",
            "",
            "MATE          SIO2",
            " .40         1.4701      -4.8E-07",
            " .80         1.4533      4.8E-07",
            "",
            "MATE TIO2",
            "0.55 2.35 -0.001",
            "",
            "MATE GAINY",
            "0.55 1.5 0.2",
            "",
            "! Sample coating definitions",
            "COAT AR",
            "MGF2 .25",
            "",
            "! designed at 0.6328 um",
            "COAT AR_HENE",
            "MGF2 .25 0",
            "",
            "COAT          AR_3L",
            "SIO2           .0872211           1                           ",
            "TIO2           .05                1",
            "MGF2              .1                         1   ",
            "                       ",
            "",
            "COAT ETALON",
            "MGF2 .25 0 4",
            "",
            "COAT AR_TAPR",
            "MGF2 .25 0 0 QUAD",
            "",
            "COAT MISSING",
            "ZNS .25",
            "",
            "COAT GAIN",
            "GAINY 0.1 1",
            "",
            "COAT I.95",
            "",
            "IDEAL SPLIT 0.50 0.50",
            "TABLE PASS45",
            "ANGL 0.0",
            "WAVE 0.45 1.0 1.0 0.0 0.0 0.0 0.0 0.0 0.0",
            "",
            "TAPR QUAD",
            "RT 2 .1",
            "",
            "ENCRYPTED ZEC_AR-16.ZEC",
        };

        private readonly string _dir;
        private readonly string _file;

        public CoatingFileImportTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "lenshh-coatimport-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _file = Path.Combine(_dir, "COATING.DAT");
            // UTF-16 with a byte-order mark, as the format's own sample files are written.
            File.WriteAllText(_file, string.Join("\r\n", Fixture), new UnicodeEncoding(false, true));
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private string Out => Path.Combine(_dir, "out");

        [Fact]
        public void ListsEveryCoatingAndSaysWhyOnesCannotBeImported()
        {
            var list = CoatingFileImport.List(_file);
            Assert.Equal(new[] { "AR", "AR_HENE", "AR_3L", "ETALON", "AR_TAPR", "MISSING", "GAIN", "I.95", "SPLIT", "PASS45", "ZEC_AR-16.ZEC" },
                         list.Select(e => e.Name).ToArray());
            Assert.Equal(new[] { "AR", "AR_HENE", "AR_3L", "AR_TAPR" }, list.Where(e => e.CanImport).Select(e => e.Name).ToArray());
            Assert.Contains("loop", list.Single(e => e.Name == "ETALON").Problem);
            Assert.Contains("ZNS", list.Single(e => e.Name == "MISSING").Problem);
            Assert.Contains("gain", list.Single(e => e.Name == "GAIN").Problem);
            Assert.Contains("IDEAL", list.Single(e => e.Name == "SPLIT").Problem);
            Assert.Contains("TABLE", list.Single(e => e.Name == "PASS45").Problem);
            Assert.Contains("encrypted", list.Single(e => e.Name == "ZEC_AR-16.ZEC").Problem);
            Assert.Contains("ideal", list.Single(e => e.Name == "I.95").Problem);
            Assert.Equal(632.8, list.Single(e => e.Name == "AR_HENE").ReferenceNm!.Value, 6);
            Assert.True(list.Single(e => e.Name == "AR").UsesWaves);
            Assert.False(list.Single(e => e.Name == "AR_3L").UsesWaves);
        }

        [Fact]
        public void WavesBecomePhysicalThicknessAtTheReferenceWavelength()
        {
            var r = CoatingFileImport.Import(_file, "AR", Out, referenceNm: 550.0);
            Assert.True(r.Ok, r.Error);
            // n(550) of MGF2 by linear interpolation between 400 and 700 nm.
            double n = 1.38 + (550.0 - 400.0) / 300.0 * (1.375 - 1.38);
            Assert.Equal(0.25 * 550.0 / n, r.ThicknessNm[0], 9);
            Assert.Equal(550.0, r.ReferenceNm!.Value, 9);

            var tfd = TfdCoating.Load(r.Path);
            Assert.Equal("AR", tfd.Name);
            var layers = tfd.LayersAt(550.0, null, null);
            Assert.Single(layers);
            Assert.Equal(n, layers[0].N, 9);
            Assert.Equal(0.0, layers[0].K, 12);
            Assert.Equal(0.25 * 550.0, layers[0].N * layers[0].ThicknessNm, 9);   // a quarter wave
        }

        [Fact]
        public void TheFilesOwnReferenceWinsUnlessTurnedOff()
        {
            var r = CoatingFileImport.Import(_file, "AR_HENE", Out, referenceNm: 550.0);
            Assert.True(r.Ok, r.Error);
            Assert.Equal(632.8, r.ReferenceNm!.Value, 9);
            Assert.Contains(r.Notes, x => x.Contains("632.8") && x.Contains("file says"));

            var r2 = CoatingFileImport.Import(_file, "AR_HENE", Out, referenceNm: 550.0, useFileReference: false, saveAs: "AR_HENE_550");
            Assert.True(r2.Ok, r2.Error);
            Assert.Equal(550.0, r2.ReferenceNm!.Value, 9);
        }

        [Fact]
        public void MicronLayersAndAbsorbingTablesAreKept()
        {
            var r = CoatingFileImport.Import(_file, "AR_3L", Out);   // no reference needed: all in µm
            Assert.True(r.Ok, r.Error);
            Assert.Null(r.ReferenceNm);
            Assert.Equal(new[] { 87.2211, 50.0, 100.0 }, r.ThicknessNm.Select(t => Math.Round(t, 6)).ToArray());
            // The tiny positive imaginary part on SIO2 is rounding; it is read as 0, with a note.
            Assert.Contains(r.Notes, x => x.Contains("SIO2") && x.Contains("k = 0"));

            var tfd = TfdCoating.Load(r.Path);
            var at = tfd.LayersAt(600.0, null, null);
            Assert.Equal(1.4701 + (600.0 - 400.0) / 400.0 * (1.4533 - 1.4701), at[0].N, 9);
            Assert.Equal(0.5 * 4.8e-7, at[0].K, 15);  // −4.8e-7 at 400 nm absorbs; +4.8e-7 at 800 nm reads as 0
            Assert.Equal(2.35, at[1].N, 12);       // one row: the same at every wavelength
            Assert.Equal(0.001, at[1].K, 12);      // k = −(−0.001): absorbing
            Assert.Equal(1.375, tfd.LayersAt(800.0, null, null)[2].N, 12);   // held past the last row
            Assert.Equal(3, tfd.Materials.Count);
            Assert.Equal(1.52, tfd.Exit!.At(550.0, null, null).N, 12);
        }

        [Fact]
        public void RefusalsSayWhy()
        {
            Assert.Contains("loop", CoatingFileImport.Import(_file, "ETALON", Out, 550).Error);
            Assert.Contains("ZNS", CoatingFileImport.Import(_file, "MISSING", Out, 550).Error);
            Assert.Contains("gain", CoatingFileImport.Import(_file, "GAIN", Out, 550).Error);
            Assert.Contains("IDEAL", CoatingFileImport.Import(_file, "SPLIT", Out, 550).Error);
            Assert.Contains("no coating called", CoatingFileImport.Import(_file, "NOPE", Out, 550).Error);
            // Waves with no wavelength to count them at.
            Assert.Contains("waves", CoatingFileImport.Import(_file, "AR", Out).Error);
            var taper = CoatingFileImport.Import(_file, "AR_TAPR", Out, 550);
            Assert.True(taper.Ok, taper.Error);
            Assert.Contains(taper.Notes, x => x.Contains("tapered"));
        }

        [Fact]
        public void AnExistingTfdIsKeptUnlessOverwriteIsAsked()
        {
            Assert.True(CoatingFileImport.Import(_file, "AR", Out, 550).Ok);
            var again = CoatingFileImport.Import(_file, "AR", Out, 600);
            Assert.False(again.Ok);
            Assert.True(again.AlreadyExists);
            Assert.True(CoatingFileImport.Import(_file, "AR", Out, 600, overwrite: true).Ok);
            double n600 = 1.38 + (600.0 - 400.0) / 300.0 * (1.375 - 1.38);
            Assert.Equal(0.25 * 600.0 / n600, TfdCoating.Load(Path.Combine(Out, "AR.tfd")).Layers[0].ThicknessNm, 9);
        }

        [Fact]
        public void APlainAsciiFileReadsToo()
        {
            var ascii = Path.Combine(_dir, "ascii.dat");
            File.WriteAllText(ascii, "MATE MGF2\n0.55 1.38 0\n\nCOAT ONE\nMGF2 0.1 1\n", new UTF8Encoding(false));
            var r = CoatingFileImport.Import(ascii, "one", Out);   // names are matched in any case
            Assert.True(r.Ok, r.Error);
            Assert.Equal("ONE", r.Name);
            Assert.Equal(100.0, r.ThicknessNm[0], 9);
        }
    }
}
