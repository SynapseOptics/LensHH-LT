using System;
using System.Globalization;
using System.Linq;
using System.Text;
using LensHH.Core.Models;
using LensHH.Core.Polarization;

namespace LensHH.Core.IO
{
    /// <summary>
    /// Text reports for the polarization analyses: a single ray surface by surface, and the
    /// pupil-averaged transmission table. Shared by the GUI, CLI, MCP and API so all four print
    /// the same numbers.
    /// </summary>
    public static class PolarizationReport
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Parse a polarization state: unpolarized, x, y, 45, rcp, lcp, or "Ex,Ey,phaseX,phaseY".</summary>
        public static PolarizationState ParseState(string? text)
        {
            var t = (text ?? "unpolarized").Trim().ToLowerInvariant();
            switch (t)
            {
                case "": case "u": case "unpol": case "unpolarized": case "unpolarised": return PolarizationState.UnpolarizedLight;
                case "x": return PolarizationState.LinearX;
                case "y": return PolarizationState.LinearY;
                case "45": return PolarizationState.Linear45;
                case "rcp": case "right": return PolarizationState.RightCircular;
                case "lcp": case "left": return PolarizationState.LeftCircular;
            }
            var p = t.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length is 2 or 4 && p.All(s => double.TryParse(s, NumberStyles.Float, Inv, out _)))
            {
                var v = p.Select(s => double.Parse(s, NumberStyles.Float, Inv)).ToArray();
                if (v[0] == 0 && v[1] == 0) throw new ArgumentException("Ex and Ey cannot both be 0.");
                return new PolarizationState
                {
                    Ex = v[0], Ey = v[1],
                    PhaseXDeg = v.Length == 4 ? v[2] : 0, PhaseYDeg = v.Length == 4 ? v[3] : 0,
                };
            }
            throw new ArgumentException(
                $"Unknown polarization '{text}'. Use unpolarized, x, y, 45, rcp, lcp, or Ex,Ey[,phaseX,phaseY] (phases in degrees).");
        }

        public static string Describe(PolarizationState s) => s.Unpolarized
            ? "Unpolarized"
            : string.Format(Inv, "Ex = {0:G6}, Ey = {1:G6}, phase x = {2:G6}°, phase y = {3:G6}°", s.Ex, s.Ey, s.PhaseXDeg, s.PhaseYDeg);

        /// <summary>One ray, surface by surface.</summary>
        public static string RayText(PolarizationRayResult r, string? title = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(title ?? "Polarization Ray Trace");
            sb.AppendLine();
            sb.AppendLine(string.Format(Inv, "Field (x, y)   : {0:F6}, {1:F6}", r.FieldX, r.FieldY));
            sb.AppendLine(string.Format(Inv, "Pupil (Px, Py) : {0:F6}, {1:F6}", r.Px, r.Py));
            sb.AppendLine(string.Format(Inv, "Wavelength     : {0:F6} µm", r.WavelengthUm));
            sb.AppendLine("Input          : " + Describe(r.Input));
            sb.AppendLine();
            if (!r.Success)
            {
                sb.AppendLine("The ray did not reach the image: " + r.FailureReason);
                return sb.ToString();
            }
            sb.AppendLine("Amplitudes are flux-normalized: |a|² is the power that passes (or is reflected) for that");
            sb.AppendLine("polarization, phases in degrees (exp(-iωt)). T int is the bulk internal transmittance of the");
            sb.AppendLine("medium before the surface; Total is the transmission of the chosen input up to that surface.");
            sb.AppendLine();
            sb.AppendLine("Surf  Type     Coating        AOI(°)    |a_s|      ph_s     |a_p|      ph_p       Ts/Rs      Tp/Rp      T int      Total");
            foreach (var s in r.Surfaces)
            {
                if (s.Interaction is "None" or "Frame")
                {
                    // The image surface, or a coordinate break: no interface, only the medium before it.
                    sb.AppendLine(string.Format(Inv, "{0,4}  {1,-8} {2,-12} {3,8} {4,9} {5,9} {6,9} {7,9} {8,10} {9,10} {10,10:F7} {11,10:F7}",
                        s.SurfaceIndex, s.Interaction == "None" ? "Image" : "Frame", "-", "-", "-", "-", "-", "-", "-", "-",
                        s.InternalTransmittance, s.CumulativeTransmission));
                    continue;
                }
                bool refl = s.Interaction == "Reflect";
                sb.AppendLine(string.Format(Inv,
                    "{0,4}  {1,-8} {2,-12} {3,8:F4} {4,9:F6} {5,9:F3} {6,9:F6} {7,9:F3} {8,10:F7} {9,10:F7} {10,10:F7} {11,10:F7}",
                    s.SurfaceIndex, s.Interaction, Trim(s.Coating, 12), s.AoiDeg,
                    s.AsMagnitude, Z(s.AsPhaseDeg), s.ApMagnitude, Z(s.ApPhaseDeg),
                    refl ? s.Rs : s.Ts, refl ? s.Rp : s.Tp, s.InternalTransmittance, s.CumulativeTransmission));
            }
            sb.AppendLine();
            sb.AppendLine(string.Format(Inv, "Transmission (input)       : {0:F7}", r.Transmission));
            sb.AppendLine(string.Format(Inv, "Transmission (unpolarized) : {0:F7}", r.TransmissionUnpolarized));
            sb.AppendLine(string.Format(Inv, "Transmission (X / Y)       : {0:F7} / {1:F7}", r.TransmissionX, r.TransmissionY));
            sb.AppendLine();
            var e = r.ExitField;
            sb.AppendLine(r.Input.Unpolarized
                ? "Exit field of the x' input state (global x, y, z: real, imaginary); unpolarized light is the mean of x' and y':"
                : "Exit field (global x, y, z: real, imaginary):");
            for (int i = 0; i < 3; i++)
                sb.AppendLine(string.Format(Inv, "  E{0} = {1,12:F8} {2,12:F8}", "xyz"[i], e[2 * i], e[2 * i + 1]));
            var d = r.ExitDirection;
            sb.AppendLine(string.Format(Inv, "Exit direction (L, M, N): {0:F8}, {1:F8}, {2:F8}", d[0], d[1], d[2]));
            var el = r.Exit;
            if (r.Input.Unpolarized)
                sb.AppendLine("The ellipse and Stokes vector below are of the exit light as a whole; its polarized part is the degree of polarization.");
            sb.AppendLine(string.Format(Inv, "Exit ellipse: orientation {0:F4}°, ellipticity {1:F4}°, axis ratio {2:F6}, {3}, degree of polarization {4:F6}",
                el.OrientationDeg, el.EllipticityDeg, el.AxisRatio, el.Handedness, el.DegreeOfPolarization));
            sb.AppendLine(string.Format(Inv, "Stokes (S0, S1, S2, S3): {0:F7}, {1:F7}, {2:F7}, {3:F7}", el.S0, el.S1, el.S2, el.S3));
            sb.AppendLine();
            JonesLines(sb, r.Jones);
            sb.AppendLine();
            sb.AppendLine("Polarization ray-tracing matrix P (global, rows; real + i·imaginary):");
            var P = r.PMatrix;
            for (int row = 0; row < 3; row++)
            {
                sb.Append("  ");
                for (int c = 0; c < 3; c++)
                {
                    int k = 2 * (3 * row + c);
                    sb.Append(string.Format(Inv, "{0,11:F7}{1}{2,10:F7}i   ", P[k], P[k + 1] < 0 ? " - " : " + ", Math.Abs(P[k + 1])));
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>The pupil-averaged transmission of every field and wavelength.</summary>
        public static string TransmissionText(TransmissionResult res, OpticalSystem system, string? title = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(title ?? "Polarization Transmission");
            sb.AppendLine();
            sb.AppendLine("Input : " + Describe(res.Input));
            sb.AppendLine(string.Format(Inv, "Grid  : {0} x {0} (px, py = -1 + 2i/{0}, i = 0..{0}, inside the pupil circle; a vignetted ray counts 0)", res.GridSize));
            sb.AppendLine();
            sb.AppendLine("Field  Hx          Hy          Wave  λ (µm)     Input       Unpolarized X           Y           Rays (passed / in pupil)");
            foreach (var p in res.Points)
            {
                sb.AppendLine(string.Format(Inv,
                    "{0,5}  {1,-10:F4}  {2,-10:F4}  {3,4}  {4,-9:F6}  {5,-10:F7}  {6,-10:F7}  {7,-10:F7}  {8,-10:F7}  {9} / {10}",
                    p.FieldIndex + 1, p.FieldX, p.FieldY, p.WavelengthIndex + 1, p.WavelengthUm,
                    p.Transmission, p.Unpolarized, p.X, p.Y, p.RaysPassed, p.RaysInPupil));
            }
            for (int f = 0; f < res.ChiefRays.Count; f++)
            {
                sb.AppendLine();
                sb.AppendLine(new string('─', 100));
                sb.Append(RayText(res.ChiefRays[f], $"Chief ray, field {f + 1}, primary wavelength"));
            }
            return sb.ToString();
        }

        private static void JonesLines(StringBuilder sb, PolarizationJones j)
        {
            sb.AppendLine("Jones matrix (input x', y' of the launch direction → exit x'', y''; real + i·imaginary):");
            sb.AppendLine("  " + C(j.Jxx) + "   " + C(j.Jxy));
            sb.AppendLine("  " + C(j.Jyx) + "   " + C(j.Jyy));
            sb.AppendLine(string.Format(Inv, "Diattenuation {0:F7}  (Tmax {1:F7}, Tmin {2:F7}; best-transmitted input at {3:F3}°, ellipticity {4:F3}°)",
                j.Diattenuation, j.TMax, j.TMin, Z(j.DiattenuationAxisDeg), Z(j.DiattenuationEllipticityDeg)));
            sb.AppendLine(j.RetardanceValid
                ? string.Format(Inv, "Retardance    {0:F5}°  (fast axis at {1:F3}°, ellipticity {2:F3}°: 0 linear, ±45 circular)",
                    Z(j.RetardanceDeg), Z(j.RetarderAxisDeg), Z(j.RetarderEllipticityDeg))
                : "Retardance    undefined (the Jones matrix is singular)");
            if (j.CrossPolarizedFraction is double c)
                sb.AppendLine(string.Format(Inv, "Cross-polarized share of the exit power: {0:E4}", c));
        }

        private static string C(System.Numerics.Complex c) =>
            string.Format(Inv, "{0,11:F7}{1}{2,10:F7}i", c.Real, c.Imaginary < 0 ? " - " : " + ", Math.Abs(c.Imaginary));

        /// <summary>A polarization pupil map: summary, then one row per pupil point.</summary>
        public static string PupilMapText(PolarizationPupilMap m, OpticalSystem system, string? title = null, bool includePoints = true)
        {
            var sb = new StringBuilder();
            sb.AppendLine(title ?? "Polarization Pupil Map");
            sb.AppendLine();
            sb.AppendLine(string.Format(Inv, "Field {0} (x, y) : {1:F6}, {2:F6}", m.FieldIndex + 1, m.FieldX, m.FieldY));
            sb.AppendLine(string.Format(Inv, "Wavelength {0}   : {1:F6} µm", m.WavelengthIndex + 1, m.WavelengthUm));
            sb.AppendLine("Input          : " + Describe(m.Input));
            sb.AppendLine(string.Format(Inv, "Grid           : {0} x {0} (px, py = -1 + 2i/{0}, i = 0..{0}, inside the pupil circle)", m.GridSize));
            sb.AppendLine(string.Format(Inv, "Rays           : {0} passed of {1} in the pupil", m.RaysPassed, m.RaysInPupil));
            sb.AppendLine();
            sb.AppendLine(string.Format(Inv, "Transmission (input / unpolarized / X / Y) : {0:F7} / {1:F7} / {2:F7} / {3:F7}",
                m.Transmission, m.TransmissionUnpolarized, m.TransmissionX, m.TransmissionY));
            sb.AppendLine(string.Format(Inv, "Diattenuation   mean {0:E4}  RMS {1:E4}  max {2:E4}", m.MeanDiattenuation, m.RmsDiattenuation, m.MaxDiattenuation));
            sb.AppendLine(string.Format(Inv, "Retardance (°)  mean {0:E4}  RMS {1:E4}  max {2:E4}", m.MeanRetardanceDeg, m.RmsRetardanceDeg, m.MaxRetardanceDeg));
            sb.AppendLine(string.Format(Inv, "Exit ellipticity, largest |χ| : {0:F4}°", m.MaxAbsEllipticityDeg));
            if (m.MeanCrossPolarizedFraction is double c)
                sb.AppendLine(string.Format(Inv, "Cross-polarized share  power-weighted mean {0:E4}  max {1:E4}", c, m.MaxCrossPolarizedFraction ?? 0));
            sb.AppendLine();
            sb.AppendLine("Jones matrices map the launch basis (x', y') to the exit basis (x'', y''): y = normalize(k × x̂),");
            sb.AppendLine("x = y × k. Amplitudes are flux-normalized; phases come from the interfaces only (no optical path).");
            sb.AppendLine("Orientation and ellipticity are of the exit light (for unpolarized input, its polarized part).");
            if (!includePoints) return sb.ToString();
            sb.AppendLine();
            sb.AppendLine("    Px        Py        T(input)    Diatten.    Retard.(°)  Orient.(°)  Ellip.(°)   DoP        Cross      " +
                          "Jxx re      Jxx im      Jxy re      Jxy im      Jyx re      Jyx im      Jyy re      Jyy im");
            int n = m.GridSize + 1;
            for (int jj = n - 1; jj >= 0; jj--)
                for (int i = 0; i < n; i++)
                {
                    var p = m.Points[jj, i];
                    if (p == null) continue;
                    if (p.Jones == null)
                    {
                        sb.AppendLine(string.Format(Inv, "{0,9:F5} {1,9:F5}  vignetted or failed", p.Px, p.Py));
                        continue;
                    }
                    var j = p.Jones;
                    sb.AppendLine(string.Format(Inv,
                        "{0,9:F5} {1,9:F5}  {2,-10:F7}  {3,-10:E3}  {4,-10}  {5,-10:F4}  {6,-10:F4}  {7,-9:F6}  {8,-9}  " +
                        "{9,10:F7}  {10,10:F7}  {11,10:F7}  {12,10:F7}  {13,10:F7}  {14,10:F7}  {15,10:F7}  {16,10:F7}",
                        p.Px, p.Py, j.TransmissionInput, j.Diattenuation,
                        j.RetardanceValid ? Z(j.RetardanceDeg).ToString("F5", Inv) : "-",
                        Z(j.Exit.OrientationDeg), Z(j.Exit.EllipticityDeg), j.Exit.DegreeOfPolarization,
                        j.CrossPolarizedFraction is double x ? x.ToString("E2", Inv) : "-",
                        j.Jxx.Real, j.Jxx.Imaginary, j.Jxy.Real, j.Jxy.Imaginary,
                        j.Jyx.Real, j.Jyx.Imaginary, j.Jyy.Real, j.Jyy.Imaginary));
                }
            return sb.ToString();
        }

        /// <summary>A phase within half a print digit of 0 prints as 0, not −0.000.</summary>
        private static double Z(double deg) => Math.Abs(deg) < 5e-4 ? 0.0 : deg;

        private static string Trim(string s, int n) =>
            string.IsNullOrEmpty(s) ? "-" : s.Length <= n ? s : s.Substring(0, n - 1) + "…";
    }
}
