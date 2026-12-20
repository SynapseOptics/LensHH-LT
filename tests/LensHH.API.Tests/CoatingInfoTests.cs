using System;
using System.IO;
using LensHH.Core.IO;
using LensHH.Core.Models;
using Xunit;

namespace LensHH.API.Tests
{
    // CoatingInfo (1.0.166): which layer faces which medium, as the polarization trace places it,
    // and the warning for a Reverse that puts the stack's substrate side towards the air. Shown on
    // the Coating tab, in the Lens Data Editor's Coating column, and by set_coating / list_coatings.
    public class CoatingInfoTests
    {
        // The shipped coatings, used as the "lens folder" so no search-folder setup is needed.
        private static string ShippedCoatings()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "catalogs", "Coatings")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "catalogs", "Coatings");
        }

        // OBJ | 1 air->N-BK7 | 2 N-BK7->F2 (cemented) | 3 F2->air | 4 mirror | IMG
        private static OpticalSystem System()
        {
            var sys = new OpticalSystem();
            string[] mats = { "", "N-BK7", "F2", "", "MIRROR", "" };
            for (int i = 0; i < mats.Length; i++) sys.Surfaces.Add(new Surface { Index = i, Material = mats[i] });
            return sys;
        }

        private static CoatingInfo Describe(int surface, string name, bool reversed = false)
        {
            var sys = System();
            var s = sys.Surfaces[surface];
            s.Coating = name;
            s.CoatingReversed = reversed;
            return CoatingInfo.Describe(sys, s, ShippedCoatings());
        }

        [Fact]
        public void FrontFace_Layer1FacesTheAir_NoWarning()
        {
            var c = Describe(1, "BBAR-VIS");
            Assert.False(c.IsMissing);
            Assert.StartsWith("Layer 1 (SiO2) faces the air in front of the surface", c.Orientation);
            Assert.Equal("", c.Warning);
            Assert.Equal("BBAR-VIS", c.ColumnText);
        }

        [Fact]
        public void BackFace_IsTurnedRoundAutomatically_NoWarning()
        {
            var c = Describe(3, "BBAR-VIS");
            Assert.StartsWith("Layer 1 (SiO2) faces the air behind it; layer 4 (Nb2O5) faces the glass (F2)", c.Orientation);
            Assert.Contains("leave Reverse off", c.Orientation);
            Assert.Equal("", c.Warning);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void ReverseOnAnAirGlassFace_Warns(int surface)
        {
            var c = Describe(surface, "BBAR-VIS", reversed: true);
            Assert.Contains("substrate side faces the air", c.Warning);
            Assert.Equal("BBAR-VIS (reversed)", c.ColumnText);
            Assert.Contains("Layer 1 (SiO2) faces the glass", c.Orientation);
        }

        [Fact]
        public void CementedFace_ReverseDoesNotWarn()
        {
            var c = Describe(2, "BBAR-VIS", reversed: true);
            Assert.Equal("", c.Warning);
            Assert.StartsWith("Layer 1 (SiO2) faces the glass (F2) behind it", c.Orientation);
        }

        [Fact]
        public void SingleLayer_IsTheSameEitherWayRound()
        {
            var c = Describe(3, "MGF2-QW", reversed: true);
            Assert.Equal("", c.Warning);
            Assert.Contains("A single layer is the same either way round", c.Orientation);
        }

        [Fact]
        public void Mirror_Layer1FacesTheLight()
        {
            var c = Describe(4, "BBAR-VIS");
            Assert.StartsWith("Layer 1 (SiO2) faces the incoming light", c.Orientation);
        }

        [Fact]
        public void MissingIgnoredAndBuiltIn()
        {
            Assert.True(Describe(1, "NO-SUCH-COATING").IsMissing);
            Assert.True(Describe(5, "IDEAL").IsIgnored);      // the image surface
            var ideal = Describe(1, "IDEAL");
            Assert.False(ideal.IsMissing || ideal.IsIgnored);
            Assert.Equal("", ideal.Orientation);
            var none = Describe(1, "");
            Assert.False(none.HasCoating);
            Assert.Equal("", none.ColumnText);
        }
    }
}
