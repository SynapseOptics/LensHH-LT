using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using LensHH.Core.Polarization;

namespace LensHH.Rendering
{
    /// <summary>What a polarization pupil map shows.</summary>
    public enum PolarizationMapKind
    {
        /// <summary>The exit polarization ellipse at each pupil point.</summary>
        Ellipse,
        Transmission,
        Diattenuation,
        Retardance,
        /// <summary>Share of the exit power orthogonal to the input state (polarized input only).</summary>
        CrossPolarization,
        /// <summary>|Jxx|, |Jxy|, |Jyx|, |Jyy|.</summary>
        JonesAmplitude,
        /// <summary>arg Jxx … arg Jyy, degrees.</summary>
        JonesPhase,
    }

    /// <summary>
    /// SVG views of a <see cref="PolarizationPupilMap"/>: polarization ellipses, false-colour maps of
    /// transmission, diattenuation, retardance and cross-polarization, and the Jones pupil.
    /// Pupil x to the right, pupil y up.
    /// </summary>
    public static class PolarizationPupilMapRenderer
    {
        public static readonly string[] KindNames =
        {
            "Polarization ellipse", "Transmission", "Diattenuation", "Retardance",
            "Cross-polarization", "Jones pupil: amplitude", "Jones pupil: phase",
        };

        /// <summary>ellipse, transmission, diattenuation, retardance, cross, jones-amplitude, jones-phase (prefixes accepted).</summary>
        public static PolarizationMapKind ParseKind(string? text)
        {
            var t = (text ?? "ellipse").Trim().ToLowerInvariant().Replace("_", "-").Replace(" ", "-");
            if (t.Length == 0 || "ellipse".StartsWith(t)) return PolarizationMapKind.Ellipse;
            if (t.StartsWith("tr")) return PolarizationMapKind.Transmission;
            if (t.StartsWith("di")) return PolarizationMapKind.Diattenuation;
            if (t.StartsWith("re")) return PolarizationMapKind.Retardance;
            if (t.StartsWith("cr")) return PolarizationMapKind.CrossPolarization;
            if (t is "jones" || t.StartsWith("jones-a") || t.StartsWith("ja")) return PolarizationMapKind.JonesAmplitude;
            if (t.StartsWith("jones-p") || t.StartsWith("jp")) return PolarizationMapKind.JonesPhase;
            throw new ArgumentException($"Unknown map '{text}'. Use ellipse, transmission, diattenuation, retardance, cross, jones-amplitude or jones-phase.");
        }

        private static string F(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

        private const int Margin = 40;
        private const int ColorBar = 62;
        private const int Header = 44;

        public static string Render(PolarizationPupilMap map, PolarizationMapKind kind, string title = "", int panelSize = 340)
        {
            if (kind == PolarizationMapKind.JonesAmplitude || kind == PolarizationMapKind.JonesPhase)
                return RenderJones(map, kind == PolarizationMapKind.JonesPhase, title, panelSize);

            int w = Margin + panelSize + ColorBar + 10, h = Header + panelSize + Margin;
            var sb = new StringBuilder();
            sb.AppendLine(F($"<svg width=\"{w}\" height=\"{h}\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"sans-serif\">"));
            sb.AppendLine(F($"<rect width=\"{w}\" height=\"{h}\" fill=\"#ffffff\"/>"));
            Title(sb, w / 2.0, title, Subtitle(map, kind));

            if (kind == PolarizationMapKind.Ellipse)
                Ellipses(sb, map, Margin, Header, panelSize);
            else
            {
                Func<PolarizationJones, double?> value = kind switch
                {
                    PolarizationMapKind.Transmission => j => j.TransmissionInput,
                    PolarizationMapKind.Diattenuation => j => j.Diattenuation,
                    PolarizationMapKind.Retardance => j => j.RetardanceValid ? j.RetardanceDeg : (double?)null,
                    _ => j => j.CrossPolarizedFraction,
                };
                string unit = kind == PolarizationMapKind.Retardance ? "degrees" : "";
                Heatmap(sb, map, value, Margin, Header, panelSize, unit, phase: false, id: kind.ToString());
            }
            sb.AppendLine("</svg>");
            return sb.ToString();
        }

        private static string Subtitle(PolarizationPupilMap m, PolarizationMapKind kind) => kind switch
        {
            PolarizationMapKind.Ellipse => m.Input.Unpolarized
                ? "Polarized part of the exit light (unpolarized input)"
                : $"Input: {m.Input}",
            PolarizationMapKind.Transmission => F($"Pupil average {m.Transmission:F5}  ({m.RaysPassed}/{m.RaysInPupil} rays)"),
            PolarizationMapKind.Diattenuation => F($"Mean {m.MeanDiattenuation:G4}   RMS {m.RmsDiattenuation:G4}   max {m.MaxDiattenuation:G4}"),
            PolarizationMapKind.Retardance => F($"Mean {m.MeanRetardanceDeg:G4}°   RMS {m.RmsRetardanceDeg:G4}°   max {m.MaxRetardanceDeg:G4}°"),
            PolarizationMapKind.CrossPolarization => m.MeanCrossPolarizedFraction is double c
                ? F($"Power-weighted mean {c:G4}   max {m.MaxCrossPolarizedFraction ?? 0:G4}")
                : "Not defined for unpolarized input",
            _ => "",
        };

        private static void Title(StringBuilder sb, double cx, string title, string sub)
        {
            if (!string.IsNullOrEmpty(title))
                sb.AppendLine(F($"<text x=\"{cx:F1}\" y=\"16\" text-anchor=\"middle\" font-size=\"13\" font-weight=\"bold\">{Esc(title)}</text>"));
            if (!string.IsNullOrEmpty(sub))
                sb.AppendLine(F($"<text x=\"{cx:F1}\" y=\"32\" text-anchor=\"middle\" font-size=\"10\" fill=\"#555\">{Esc(sub)}</text>"));
        }

        // Grid point (j, i) → cell centre; py up.
        private static (double x, double y, double cell) Cell(PolarizationPupilMap m, int j, int i, double x0, double y0, int size)
        {
            int n = m.GridSize + 1;
            double cell = (double)size / n;
            return (x0 + (i + 0.5) * cell, y0 + (n - 1 - j + 0.5) * cell, cell);
        }

        private static void Outline(StringBuilder sb, PolarizationPupilMap m, double x0, double y0, int size)
        {
            int n = m.GridSize + 1;
            double cell = (double)size / n;
            double r = (m.GridSize / 2.0 + 0.5) * cell;
            sb.AppendLine(F($"<circle cx=\"{x0 + size / 2.0:F1}\" cy=\"{y0 + size / 2.0:F1}\" r=\"{r:F1}\" fill=\"none\" stroke=\"#666\" stroke-width=\"1.2\"/>"));
            sb.AppendLine(F($"<text x=\"{x0 + size / 2.0:F1}\" y=\"{y0 + size + 16:F1}\" text-anchor=\"middle\" font-size=\"10\" fill=\"#444\">Px</text>"));
            sb.AppendLine(F($"<text x=\"{x0 - 26:F1}\" y=\"{y0 + size / 2.0:F1}\" text-anchor=\"middle\" font-size=\"10\" fill=\"#444\">Py</text>"));
        }

        private static void Heatmap(StringBuilder sb, PolarizationPupilMap m, Func<PolarizationJones, double?> value,
            double x0, double y0, int size, string unit, bool phase, string id)
        {
            int n = m.GridSize + 1;
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    if (m.Points[j, i]?.Jones is { } jn && value(jn) is double v) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
            bool any = lo <= hi;
            if (phase) { double a = any ? Math.Max(Math.Abs(lo), Math.Abs(hi)) : 180; a = Math.Max(a, 1e-9); lo = -a; hi = a; }
            else if (any)
            {
                if (hi - lo < 1e-12 * Math.Max(1.0, Math.Abs(hi))) { lo -= 0.5e-12 + Math.Abs(lo) * 1e-6; hi += 0.5e-12 + Math.Abs(hi) * 1e-6; }
            }
            else { lo = 0; hi = 1; }

            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    var p = m.Points[j, i];
                    if (p == null) continue;
                    var (cx, cy, cell) = Cell(m, j, i, x0, y0, size);
                    string fill = "#000000"; // vignetted
                    if (p.Jones != null)
                    {
                        if (value(p.Jones) is double v)
                            fill = phase ? Diverging((v - lo) / (hi - lo) * 2 - 1) : Sequential((v - lo) / (hi - lo));
                        else fill = "#bbbbbb";
                    }
                    sb.Append(F($"<rect x=\"{cx - cell / 2:F2}\" y=\"{cy - cell / 2:F2}\" width=\"{cell + 0.05:F2}\" height=\"{cell + 0.05:F2}\" fill=\"{fill}\"/>"));
                }
            sb.AppendLine();
            Outline(sb, m, x0, y0, size);

            // Colour bar
            double bx = x0 + size + 12, bt = y0 + 8, bh = size - 16, bw = 11;
            int steps = 96;
            for (int k = 0; k < steps; k++)
            {
                double t = 1.0 - (k + 0.5) / steps;
                string c = phase ? Diverging(t * 2 - 1) : Sequential(t);
                sb.Append(F($"<rect x=\"{bx:F1}\" y=\"{bt + k * bh / steps:F2}\" width=\"{bw}\" height=\"{bh / steps + 0.3:F2}\" fill=\"{c}\"/>"));
            }
            sb.AppendLine(F($"<rect x=\"{bx:F1}\" y=\"{bt:F1}\" width=\"{bw}\" height=\"{bh:F1}\" fill=\"none\" stroke=\"#999\" stroke-width=\"0.5\"/>"));
            if (any || phase)
            {
                sb.AppendLine(F($"<text x=\"{bx + bw + 3:F1}\" y=\"{bt + 4:F1}\" font-size=\"9\">{Num(hi)}</text>"));
                sb.AppendLine(F($"<text x=\"{bx + bw + 3:F1}\" y=\"{bt + bh / 2 + 3:F1}\" font-size=\"9\">{Num(0.5 * (lo + hi))}</text>"));
                sb.AppendLine(F($"<text x=\"{bx + bw + 3:F1}\" y=\"{bt + bh + 3:F1}\" font-size=\"9\">{Num(lo)}</text>"));
            }
            if (!string.IsNullOrEmpty(unit))
                sb.AppendLine(F($"<text x=\"{bx:F1}\" y=\"{bt + bh + 16:F1}\" font-size=\"8\" fill=\"#666\">{Esc(unit)}</text>"));
            _ = id;
        }

        private static void Ellipses(StringBuilder sb, PolarizationPupilMap m, double x0, double y0, int size)
        {
            int n = m.GridSize + 1;
            int step = Math.Max(1, (int)Math.Ceiling(m.GridSize / 16.0));
            int mid = m.GridSize / 2;
            // Scale: the largest glyph fills its cell.
            double amax = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    if (m.Points[j, i]?.Jones is { } jn) amax = Math.Max(amax, Glyph(m, jn).amp);
            if (!(amax > 0)) amax = 1;
            Outline(sb, m, x0, y0, size);
            for (int j = 0; j < n; j++)
            {
                if ((j - mid) % step != 0) continue;
                for (int i = 0; i < n; i++)
                {
                    if ((i - mid) % step != 0) continue;
                    var p = m.Points[j, i];
                    if (p == null) continue;
                    var (cx, cy, cell) = Cell(m, j, i, x0, y0, size);
                    double r = 0.45 * cell * step;
                    if (p.Jones == null)
                    {
                        sb.AppendLine(F($"<circle cx=\"{cx:F1}\" cy=\"{cy:F1}\" r=\"1.5\" fill=\"#000\"/>"));
                        continue;
                    }
                    var g = Glyph(m, p.Jones);
                    double s = r * g.amp / amax;
                    double a = s, b = s * Math.Tan(Math.Abs(g.chi) * Math.PI / 180.0);
                    string color = Math.Abs(g.chi) < 0.5 ? "#222222" : g.chi > 0 ? "#c0392b" : "#1f5fbf";
                    // SVG y is down: rotate by −ψ to keep ψ counter-clockwise from +x.
                    if (b < 0.35) // effectively linear: a line
                    {
                        double c = Math.Cos(g.psi * Math.PI / 180.0) * a, sn = Math.Sin(g.psi * Math.PI / 180.0) * a;
                        sb.AppendLine(F($"<line x1=\"{cx - c:F2}\" y1=\"{cy + sn:F2}\" x2=\"{cx + c:F2}\" y2=\"{cy - sn:F2}\" stroke=\"{color}\" stroke-width=\"1.1\"/>"));
                    }
                    else
                        sb.AppendLine(F($"<ellipse cx=\"{cx:F2}\" cy=\"{cy:F2}\" rx=\"{a:F2}\" ry=\"{b:F2}\" transform=\"rotate({-g.psi:F2} {cx:F2} {cy:F2})\" fill=\"none\" stroke=\"{color}\" stroke-width=\"1.1\"/>"));
                }
            }
            // Legend
            double ly = y0 + size + 28;
            sb.AppendLine(F($"<line x1=\"{x0:F1}\" y1=\"{ly - 3:F1}\" x2=\"{x0 + 14:F1}\" y2=\"{ly - 3:F1}\" stroke=\"#222222\" stroke-width=\"1.2\"/>"));
            sb.AppendLine(F($"<text x=\"{x0 + 18:F1}\" y=\"{ly:F1}\" font-size=\"9\" fill=\"#222\">linear</text>"));
            sb.AppendLine(F($"<ellipse cx=\"{x0 + 70:F1}\" cy=\"{ly - 3:F1}\" rx=\"7\" ry=\"3.5\" fill=\"none\" stroke=\"#c0392b\" stroke-width=\"1.2\"/>"));
            sb.AppendLine(F($"<text x=\"{x0 + 80:F1}\" y=\"{ly:F1}\" font-size=\"9\" fill=\"#c0392b\">right-handed</text>"));
            sb.AppendLine(F($"<ellipse cx=\"{x0 + 152:F1}\" cy=\"{ly - 3:F1}\" rx=\"7\" ry=\"3.5\" fill=\"none\" stroke=\"#1f5fbf\" stroke-width=\"1.2\"/>"));
            sb.AppendLine(F($"<text x=\"{x0 + 162:F1}\" y=\"{ly:F1}\" font-size=\"9\" fill=\"#1f5fbf\">left-handed</text>"));
            sb.AppendLine(F($"<text x=\"{x0 + 225:F1}\" y=\"{ly:F1}\" font-size=\"9\" fill=\"#666\">size: field amplitude</text>"));
        }

        /// <summary>Glyph of one point: the exit ellipse, its size the field amplitude (√T; for unpolarized
        /// input the polarized part, √(T·DoP)).</summary>
        private static (double amp, double psi, double chi) Glyph(PolarizationPupilMap m, PolarizationJones j)
        {
            var e = j.Exit;
            double amp = m.Input.Unpolarized ? Math.Sqrt(Math.Max(0, e.S0 * e.DegreeOfPolarization)) : Math.Sqrt(Math.Max(0, e.S0));
            return (amp, e.OrientationDeg, e.EllipticityDeg);
        }

        private static string RenderJones(PolarizationPupilMap m, bool phase, string title, int panelSize)
        {
            int p = Math.Max(160, panelSize * 2 / 3);
            int cw = Margin + p + ColorBar + 6;
            int ch = 22 + p + Margin - 8;
            int w = 2 * cw + 10, h = Header + 2 * ch;
            var sb = new StringBuilder();
            sb.AppendLine(F($"<svg width=\"{w}\" height=\"{h}\" xmlns=\"http://www.w3.org/2000/svg\" font-family=\"sans-serif\">"));
            sb.AppendLine(F($"<rect width=\"{w}\" height=\"{h}\" fill=\"#ffffff\"/>"));
            Title(sb, w / 2.0, title, phase
                ? "Phase of each element, degrees (interfaces only; the geometric wavefront is not included)"
                : "Amplitude of each element (flux-normalized: |J e|² is the transmitted power)");
            string[] names = { "Jxx", "Jxy", "Jyx", "Jyy" };
            for (int e = 0; e < 4; e++)
            {
                int k = e;
                Func<PolarizationJones, double?> v = jn =>
                {
                    Complex c = k switch { 0 => jn.Jxx, 1 => jn.Jxy, 2 => jn.Jyx, _ => jn.Jyy };
                    if (phase) return c.Magnitude > 1e-9 ? c.Phase * 180.0 / Math.PI : (double?)null;
                    return c.Magnitude;
                };
                double x0 = (e % 2) * cw + Margin, y0 = Header + (e / 2) * ch + 18;
                sb.AppendLine(F($"<text x=\"{x0 + p / 2.0:F1}\" y=\"{y0 - 5:F1}\" text-anchor=\"middle\" font-size=\"11\" font-weight=\"bold\">{(phase ? "arg " : "|")}{names[e]}{(phase ? "" : "|")}</text>"));
                Heatmap(sb, m, v, x0, y0, p, phase ? "degrees" : "", phase, names[e]);
            }
            sb.AppendLine("</svg>");
            return sb.ToString();
        }

        private static string Num(double v)
        {
            double a = Math.Abs(v);
            if (a == 0) return "0";
            if (a >= 1e4 || a < 1e-3) return v.ToString("0.00E+0", CultureInfo.InvariantCulture);
            return v.ToString(a >= 100 ? "F1" : a >= 1 ? "F3" : "F4", CultureInfo.InvariantCulture);
        }

        // A perceptually ordered dark-blue → teal → yellow ramp (viridis-like), t in [0, 1].
        private static readonly double[,] Ramp =
        {
            { 0.267, 0.005, 0.329 }, { 0.283, 0.141, 0.458 }, { 0.254, 0.265, 0.530 }, { 0.207, 0.372, 0.553 },
            { 0.164, 0.471, 0.558 }, { 0.128, 0.567, 0.551 }, { 0.135, 0.659, 0.518 }, { 0.267, 0.749, 0.441 },
            { 0.478, 0.821, 0.318 }, { 0.741, 0.873, 0.150 }, { 0.993, 0.906, 0.144 },
        };

        private static string Sequential(double t)
        {
            if (double.IsNaN(t)) t = 0;
            t = Math.Max(0, Math.Min(1, t));
            int last = Ramp.GetLength(0) - 1;
            double x = t * last;
            int k = Math.Min(last - 1, (int)x);
            double f = x - k;
            int c(int ch) => (int)Math.Round(255 * (Ramp[k, ch] + f * (Ramp[k + 1, ch] - Ramp[k, ch])));
            return F($"rgb({c(0)},{c(1)},{c(2)})");
        }

        private static string Diverging(double v)
        {
            v = Math.Max(-1, Math.Min(1, double.IsNaN(v) ? 0 : v));
            int r, g, b;
            if (v < 0) { double t = 1 + v; r = (int)(t * 255); g = (int)(50 + t * 205); b = (int)(200 + t * 55); }
            else { double t = v; r = (int)(255 - t * 55); g = (int)(255 - t * 225); b = (int)(255 - t * 225); }
            return F($"rgb({Cl(r)},{Cl(g)},{Cl(b)})");
        }

        private static int Cl(int v) => v < 0 ? 0 : v > 255 ? 255 : v;

        private static string Esc(string s) =>
            s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    }
}
