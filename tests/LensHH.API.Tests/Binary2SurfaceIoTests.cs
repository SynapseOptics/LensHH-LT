using System.IO;
using System.Text;
using LensHH.Core.Enums;
using LensHH.Core.IO;
using LensHH.Core.Models;
using Xunit;

namespace LensHH.API.Tests
{
    // Binary 2 diffractive surface (base type, LT and PRO). Sag = even asphere; phase
    // φ = M·Σ A_i (r/R)^{2i} in the generic slots: Setting 1 = M, Setting 2 = N,
    // Parameter 1 = R, Parameters 2..9 = A1..A8.
    // .zmx: TYPE BINARY_2, PARM 0 = M, PARM 1-8 = asphere, XDAT 1 = N, XDAT 2 = R, XDAT 3.. = A_i.
    public class Binary2SurfaceIoTests
    {
        private static OpticalSystem MinimalSystem(Surface b)
        {
            var sys = new OpticalSystem { Aperture = new Aperture(ApertureType.EPD, 10.0) };
            sys.Surfaces.Add(new Surface { Index = 0, Thickness = double.PositiveInfinity });
            b.Index = 1; sys.Surfaces.Add(b);
            sys.Surfaces.Add(new Surface { Index = 2, Thickness = 0 });
            sys.Wavelengths.Add(new Wavelength(0.5876, 1.0, true));
            sys.Fields.Add(new Field { Y = 0 });
            return sys;
        }

        private static Surface Sample()
        {
            var b = new Surface { Thickness = 5.6, Curvature = 0.1859, Conic = -0.6 };
            Binary2Phase.Initialize(b);
            b.AsphericCoefficients[1] = -4.4316e-06;
            b.SetSetting(Binary2Phase.OrderSetting, 2);
            b.SetSetting(Binary2Phase.TermCountSetting, 3);
            b.SetParameter(Binary2Phase.NormRadiusParameter, 2.5);
            b.SetParameter(Binary2Phase.CoefficientParameter(1), -29.345);
            b.SetParameter(Binary2Phase.CoefficientParameter(2), -0.2434);
            b.SetParameter(Binary2Phase.CoefficientParameter(3), 0.0125);
            return b;
        }

        private static void AssertSample(Surface s)
        {
            Assert.Equal(SurfaceType.Binary2, s.Type);
            Assert.Equal(0.1859, s.Curvature, 12);
            Assert.Equal(-0.6, s.Conic, 12);
            Assert.Equal(-4.4316e-06, s.AsphericCoefficients[1], 15);
            Assert.Equal(2, Binary2Phase.Order(s));
            Assert.Equal(3, Binary2Phase.TermCount(s));
            Assert.Equal(2.5, Binary2Phase.NormRadius(s), 12);
            Assert.Equal(-29.345, Binary2Phase.Coefficient(s, 1), 12);
            Assert.Equal(-0.2434, Binary2Phase.Coefficient(s, 2), 12);
            Assert.Equal(0.0125, Binary2Phase.Coefficient(s, 3), 12);
        }

        [Fact]
        public void LhltRoundTrip_PreservesPhaseAndVariable()
        {
            var b = Sample();
            b.ParameterVariable[Binary2Phase.CoefficientParameter(1) - 1] = true;   // A1 variable
            var path = Path.GetTempFileName() + ".lhlt";
            try
            {
                LhltWriter.Write(MinimalSystem(b), path);
                var s = LhltReader.Read(path).System.Surfaces[1];
                AssertSample(s);
                Assert.True(s.ParameterVariable[Binary2Phase.CoefficientParameter(1) - 1]);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void ZmxRoundTrip_PreservesPhase()
        {
            var path = Path.GetTempFileName() + ".zmx";
            try
            {
                ZmxWriter.Write(MinimalSystem(Sample()), path);
                var text = File.ReadAllText(path);
                Assert.Contains("TYPE BINARY_2", text);
                Assert.Contains("PARM 0 2", text);
                AssertSample(ZmxReader.Read(path).Surfaces[1]);
            }
            finally { File.Delete(path); }
        }

        private const string Header = @"TITL B2
ENPD 12
FTYP 0 0 1 1 0 0 0 0 0
WAVM 1 0.5875618 1.0
PWAV 1
SURF 0
  TYPE STANDARD
  CURV 0
  DISZ INFINITY
SURF 1
  STOP
  TYPE BINARY_2
  CURV 1.859081613682840861E-01 0 0 0 0 """"
  PARM 0 1
  PARM 1 0
  PARM 2 -4.431610182179e-06
  PARM 3 -1.499643455262e-06
";
        private const string Footer = @"  DISZ 5.6
  CONI -0.6
SURF 2
  TYPE STANDARD
  CURV 0
  DISZ 0
";

        private static OpticalSystem ReadText(string zmx)
        {
            var path = Path.GetTempFileName() + ".zmx";
            File.WriteAllText(path, zmx, Encoding.UTF8);
            try { return ZmxReader.Read(path); }
            finally { File.Delete(path); }
        }

        // The Edmund hybrid-aspheric stock lenses (catalogs/Lenses/EdmundOptics/.../21-222.zmx)
        // carry their phase in extra data. Before Binary 2 support it was dropped without a word.
        [Fact]
        public void ZmxImport_EdmundStyle_ReadsSagAndPhase()
        {
            var s = ReadText(Header + @"  XDAT 1 2.000000000000E+00 0 0 1.000000000000E+00 0.000000000000E+00 0 """"
  XDAT 2 1.000000000000E+00 0 0 1.000000000000E+00 0.000000000000E+00 0 """"
  XDAT 3 -2.934539621551E+01 0 0 1.000000000000E+00 0.000000000000E+00 0 """"
  XDAT 4 -2.434332585582E-01 0 0 1.000000000000E+00 0.000000000000E+00 0 """"
" + Footer).Surfaces[1];
            Assert.Equal(SurfaceType.Binary2, s.Type);
            Assert.Equal(-0.6, s.Conic, 12);
            Assert.Equal(-4.431610182179e-06, s.AsphericCoefficients[1], 1e-18);
            Assert.Equal(1, Binary2Phase.Order(s));
            Assert.Equal(2, Binary2Phase.TermCount(s));
            Assert.Equal(1.0, Binary2Phase.NormRadius(s), 12);
            Assert.Equal(-29.34539621551, Binary2Phase.Coefficient(s, 1), 11);
            Assert.Equal(-0.2434332585582, Binary2Phase.Coefficient(s, 2), 13);
        }

        // More non-zero terms than LensHH carries: refuse, don't truncate (that would load a
        // different lens without saying so). Trailing zero terms are harmless and accepted.
        [Fact]
        public void ZmxImport_TooManyTerms_IsRefused_TrailingZerosAccepted()
        {
            var sb = new StringBuilder(Header);
            sb.AppendLine("  XDAT 1 9 0 0 1 0 0 \"\"");
            sb.AppendLine("  XDAT 2 1 0 0 1 0 0 \"\"");
            for (int i = 1; i <= 9; i++) sb.AppendLine($"  XDAT {i + 2} {(i == 9 ? "0.5" : "-1")} 0 0 1 0 0 \"\"");
            Assert.ThrowsAny<System.Exception>(() => ReadText(sb.ToString() + Footer));

            var ok = new StringBuilder(Header);
            ok.AppendLine("  XDAT 1 9 0 0 1 0 0 \"\"");
            ok.AppendLine("  XDAT 2 1 0 0 1 0 0 \"\"");
            for (int i = 1; i <= 9; i++) ok.AppendLine($"  XDAT {i + 2} {(i == 9 ? "0" : "-1")} 0 0 1 0 0 \"\"");
            var s = ReadText(ok.ToString() + Footer).Surfaces[1];
            Assert.Equal(Binary2Phase.MaxTerms, Binary2Phase.TermCount(s));
        }

        // Only the Zemax file holds the phase. Every other writer refuses rather than write the
        // bare asphere, which would be a different lens; nothing is written.
        [Theory]
        [InlineData("codev")]
        [InlineData("oslo")]
        [InlineData("optalix")]
        [InlineData("optiland")]
        public void OtherExports_RefuseADiffractiveLens(string format)
        {
            var sys = MinimalSystem(Sample());
            var path = Path.Combine(Path.GetTempPath(), "b2-refuse-" + System.Guid.NewGuid().ToString("N"));
            var ex = Assert.Throws<System.InvalidOperationException>(() =>
            {
                switch (format)
                {
                    case "codev": CodeVWriter.Write(sys, path); break;
                    case "oslo": OsloWriter.Write(sys, path); break;
                    case "optalix": OptalixWriter.Write(sys, path); break;
                    default: OptilandWriter.Write(sys, path, install: false); break;
                }
            });
            Assert.Contains("diffractive", ex.Message);
            Assert.False(File.Exists(path));
            Assert.False(LensSymmetry.IsPlainCentred(sys));
        }

        // An .lhlt Binary 2 whose radius is not positive would trace with no phase at all.
        [Fact]
        public void Lhlt_WithUnusableRadius_IsRefused()
        {
            var b = Sample();
            b.SetParameter(Binary2Phase.NormRadiusParameter, 0.0);
            var path = Path.GetTempFileName() + ".lhlt";
            try
            {
                LhltWriter.Write(MinimalSystem(b), path);
                var ex = Assert.Throws<InvalidDataException>(() => LhltReader.Read(path));
                Assert.Contains("normalization radius", ex.Message);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void ApiSetDiffractive_ConvertsAndRefuses()
        {
            var session = new LensHHSession();
            session.NewSystem();
            var s = session.System.Surfaces[1];
            double c = s.Curvature;

            session.SetDiffractive(1, order: 1, normRadius: 5.0, coefficients: new[] { -12.0, 0.25 });
            Assert.Equal(SurfaceType.Binary2, s.Type);
            Assert.Equal(c, s.Curvature);
            Assert.Equal(2, Binary2Phase.TermCount(s));
            Assert.Equal(-12.0, Binary2Phase.Coefficient(s, 1));

            Assert.Throws<System.InvalidOperationException>(() => session.SetDiffractive(1, normRadius: -1.0));
            Assert.Equal(5.0, Binary2Phase.NormRadius(s));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => session.SetDiffractive(0));
        }
    }
}
