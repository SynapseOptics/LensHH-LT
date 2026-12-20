using System.Globalization;
using LensHH.Core.IO;

namespace LensHH.Mcp
{
    /// <summary>
    /// The polarization analysis settings the MCP session remembers, like the GUI's Polarization
    /// window: a value given to any polarization tool is kept and used by the later calls that do
    /// not give one. They last for the session (a new lens keeps them) and are shown and reset by
    /// polarization_settings.
    /// </summary>
    public sealed class PolarizationSettings
    {
        public const string DefaultInput = "unpolarized";
        public const int DefaultGridSize = 32;
        public const string DefaultShow = "ellipse";

        /// <summary>Input state as text: unpolarized, x, y, 45, rcp, lcp or Ex,Ey[,phaseX,phaseY].</summary>
        public string Input { get; private set; } = DefaultInput;
        public bool Coatings { get; set; } = true;
        public bool BulkAbsorption { get; set; } = true;
        public bool UseVignettingFactors { get; set; }
        /// <summary>Pupil grid of the transmission analysis (N gives (N+1) x (N+1) points).</summary>
        public int TransmissionGridSize { get; private set; } = DefaultGridSize;
        /// <summary>Pupil grid of the pupil map.</summary>
        public int MapGridSize { get; private set; } = DefaultGridSize;
        /// <summary>Pupil map view: ellipse, transmission, diattenuation, retardance, cross,
        /// jones-amplitude or jones-phase.</summary>
        public string MapShow { get; private set; } = DefaultShow;

        /// <summary>Set the input; throws ArgumentException (and keeps the old one) when it does not parse.</summary>
        public void SetInput(string value)
        {
            PolarizationReport.ParseState(value);
            Input = value.Trim();
        }

        public void SetTransmissionGridSize(int n) => TransmissionGridSize = Clamp(n);
        public void SetMapGridSize(int n) => MapGridSize = Clamp(n);

        /// <summary>Set the pupil map view; throws ArgumentException when it is not one.</summary>
        public void SetMapShow(string value)
        {
            var kind = LensHH.Rendering.PolarizationPupilMapRenderer.ParseKind(value);
            MapShow = ShowNames[(int)kind];
        }

        public static readonly string[] ShowNames =
            { "ellipse", "transmission", "diattenuation", "retardance", "cross", "jones-amplitude", "jones-phase" };

        public void Reset()
        {
            Input = DefaultInput;
            Coatings = true;
            BulkAbsorption = true;
            UseVignettingFactors = false;
            TransmissionGridSize = DefaultGridSize;
            MapGridSize = DefaultGridSize;
            MapShow = DefaultShow;
        }

        private static int Clamp(int n) => n < 2 ? 2 : n > 256 ? 256 : n;

        /// <summary>One line naming the settings that apply to every analysis.</summary>
        public string Summary() => string.Format(CultureInfo.InvariantCulture,
            "Settings: input {0}; coatings {1}; bulk absorption {2}; vignetting factors {3}.",
            Input, OnOff(Coatings), OnOff(BulkAbsorption), OnOff(UseVignettingFactors));

        /// <summary>Every setting, one per line.</summary>
        public string Describe() => string.Join("\n",
            "Polarization settings (kept for this session; a value given to any polarization tool replaces them):",
            $"  input                  : {Input}",
            $"  coatings               : {OnOff(Coatings)}",
            $"  bulkAbsorption         : {OnOff(BulkAbsorption)}",
            $"  useVignettingFactors   : {OnOff(UseVignettingFactors)}",
            $"  transmission gridSize  : {TransmissionGridSize}",
            $"  pupil map gridSize     : {MapGridSize}",
            $"  pupil map show         : {MapShow}");

        private static string OnOff(bool b) => b ? "on" : "off";
    }
}
