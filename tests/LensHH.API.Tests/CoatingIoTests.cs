using System.IO;
using LensHH.Core.Enums;
using LensHH.Core.IO;
using LensHH.Core.Models;
using LensHH.Core.Polarization;
using Xunit;

namespace LensHH.API.Tests
{
    // Surface coatings (1.0.166): a coating is a name, saved in .lhlt (omitted when uncoated)
    // and as COAT <name> in .zmx; the polarization report parses its input states.
    public class CoatingIoTests
    {
        private static OpticalSystem Lens()
        {
            var sys = new OpticalSystem { Aperture = new Aperture(ApertureType.EPD, 10.0) };
            sys.Surfaces.Add(new Surface { Index = 0, Thickness = double.PositiveInfinity });
            sys.Surfaces.Add(new Surface { Index = 1, Radius = 50, Thickness = 5, Material = "N-BK7", IsStop = true, Coating = "MGF2-QW" });
            sys.Surfaces.Add(new Surface { Index = 2, Radius = -50, Thickness = 47, Coating = "BBAR-VIS", CoatingReversed = true });
            sys.Surfaces.Add(new Surface { Index = 3 });
            sys.Wavelengths.Add(new Wavelength(0.5876, 1.0, true));
            sys.Fields.Add(new Field { Y = 0 });
            return sys;
        }

        [Fact]
        public void Lhlt_RoundTrip_KeepsCoatings_AndOmitsThemWhenUncoated()
        {
            var path = Path.GetTempFileName() + ".lhlt";
            try
            {
                LhltWriter.Write(Lens(), path);
                var text = File.ReadAllText(path);
                Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(text, "\"Coating\"").Count);
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "\"CoatingReversed\""));
                var s = LhltReader.Read(path).System.Surfaces;
                Assert.Equal("MGF2-QW", s[1].Coating);
                Assert.False(s[1].CoatingReversed);
                Assert.Equal("BBAR-VIS", s[2].Coating);
                Assert.True(s[2].CoatingReversed);
                Assert.Equal("", s[3].Coating);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Zmx_RoundTrip_KeepsCoatingNames()
        {
            var path = Path.GetTempFileName() + ".zmx";
            try
            {
                ZmxWriter.Write(Lens(), path);
                var text = File.ReadAllText(path);
                Assert.Contains("COAT MGF2-QW", text);
                Assert.Contains("COAT BBAR-VIS", text);
                var s = ZmxReader.Read(path).Surfaces;
                Assert.Equal("MGF2-QW", s[1].Coating);
                Assert.Equal("BBAR-VIS", s[2].Coating);
            }
            finally { File.Delete(path); }
        }

        [Theory]
        [InlineData("unpolarized", true, 0, 0, 0, 0)]
        [InlineData("x", false, 1, 0, 0, 0)]
        [InlineData("Y", false, 0, 1, 0, 0)]
        [InlineData("rcp", false, 1, 1, 0, 90)]
        [InlineData("1,0.5,45,30", false, 1, 0.5, 45, 30)]
        public void PolarizationStates_Parse(string text, bool unpol, double ex, double ey, double px, double py)
        {
            var s = PolarizationReport.ParseState(text);
            Assert.Equal(unpol, s.Unpolarized);
            if (unpol) return;
            Assert.Equal(ex, s.Ex); Assert.Equal(ey, s.Ey);
            Assert.Equal(px, s.PhaseXDeg); Assert.Equal(py, s.PhaseYDeg);
        }

        [Fact]
        public void PolarizationStates_RejectNonsense()
        {
            Assert.Throws<System.ArgumentException>(() => PolarizationReport.ParseState("sideways"));
            Assert.Throws<System.ArgumentException>(() => PolarizationReport.ParseState("0,0"));
        }
    }
}
