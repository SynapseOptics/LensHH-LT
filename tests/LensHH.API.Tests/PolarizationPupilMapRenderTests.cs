using System;
using System.Numerics;
using System.Xml.Linq;
using LensHH.Core.Enums;
using LensHH.Core.IO;
using LensHH.Core.Models;
using LensHH.Core.Polarization;
using LensHH.Rendering;
using Xunit;

namespace LensHH.API.Tests
{
    // Polarization pupil maps (1.0.166 phase 2): the renderer and the text report, on a synthetic
    // map (a linear retarder whose retardance grows with the pupil radius, one vignetted point).
    public class PolarizationPupilMapRenderTests
    {
        private static PolarizationPupilMap Map(PolarizationState input, int n = 8)
        {
            var m = new PolarizationPupilMap
            {
                GridSize = n, Input = input, WavelengthUm = 0.55, FieldY = 10,
                Points = new PolarizationPupilPoint?[n + 1, n + 1],
                MeanCrossPolarizedFraction = input.Unpolarized ? null : 0.0005,
            };
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    double px = -1 + 2.0 * i / n, py = -1 + 2.0 * j / n;
                    if (px * px + py * py > 1 + 1e-12) continue;
                    m.RaysInPupil++;
                    var pt = new PolarizationPupilPoint { Px = px, Py = py };
                    m.Points[j, i] = pt;
                    if (i == n / 2 && j == n) continue; // vignetted
                    m.RaysPassed++;
                    double d = 20.0 * (px * px + py * py), h = d * Math.PI / 360.0;
                    pt.Jones = new PolarizationJones
                    {
                        Jxx = Complex.FromPolarCoordinates(0.9, -h), Jyy = Complex.FromPolarCoordinates(0.9, h),
                        TransmissionInput = 0.81, Diattenuation = 0.01 * px * px, RetardanceValid = true, RetardanceDeg = d,
                        CrossPolarizedFraction = input.Unpolarized ? null : 0.001 * py * py,
                        Exit = new PolarizationEllipse { S0 = 0.81, S1 = 0.81, DegreeOfPolarization = 1, EllipticityDeg = py * 10, OrientationDeg = px * 30 },
                    };
                }
            return m;
        }

        [Theory]
        [InlineData("ellipse", PolarizationMapKind.Ellipse)]
        [InlineData("transmission", PolarizationMapKind.Transmission)]
        [InlineData("diat", PolarizationMapKind.Diattenuation)]
        [InlineData("retardance", PolarizationMapKind.Retardance)]
        [InlineData("cross", PolarizationMapKind.CrossPolarization)]
        [InlineData("jones", PolarizationMapKind.JonesAmplitude)]
        [InlineData("jones-phase", PolarizationMapKind.JonesPhase)]
        public void EveryKind_ParsesAndRendersWellFormedSvg(string name, PolarizationMapKind kind)
        {
            Assert.Equal(kind, PolarizationPupilMapRenderer.ParseKind(name));
            foreach (var st in new[] { PolarizationState.LinearX, PolarizationState.UnpolarizedLight })
            {
                var svg = PolarizationPupilMapRenderer.Render(Map(st), kind, "Field 1 <test>");
                var doc = XDocument.Parse(svg); // throws if malformed
                Assert.Equal("svg", doc.Root!.Name.LocalName);
                Assert.Contains("Field 1 &lt;test&gt;", svg);
                Assert.DoesNotContain("NaN", svg);
            }
        }

        [Fact]
        public void UnknownKind_Throws() =>
            Assert.Throws<ArgumentException>(() => PolarizationPupilMapRenderer.ParseKind("bogus"));

        [Fact]
        public void Report_ListsEveryPointInThePupil_AndMarksVignettedOnes()
        {
            var m = Map(PolarizationState.LinearX);
            var sys = new OpticalSystem();
            var full = PolarizationReport.PupilMapText(m, sys);
            Assert.Contains("vignetted or failed", full);
            int rows = 0;
            foreach (var line in full.Split('\n'))
                if (line.Length > 20 && char.IsWhiteSpace(line[0]) && (line.TrimStart().StartsWith("-") || char.IsDigit(line.TrimStart()[0]))
                    && line.Contains("  ")) rows++;
            Assert.Equal(m.RaysInPupil, rows);
            var summary = PolarizationReport.PupilMapText(m, sys, null, includePoints: false);
            Assert.DoesNotContain("vignetted or failed", summary);
            Assert.Contains("Cross-polarized share", summary);
            Assert.DoesNotContain("Cross-polarized share", PolarizationReport.PupilMapText(Map(PolarizationState.UnpolarizedLight), sys, null, false));
        }
    }
}
