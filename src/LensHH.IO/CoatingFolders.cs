using System;
using System.Collections.Generic;
using System.IO;
using LensHH.Core.Polarization;

namespace LensHH.Core.IO
{
    /// <summary>
    /// Where coatings are looked for. A surface names its coating; the name resolves to a
    /// ThinFilmDesigner design file <c>&lt;name&gt;.tfd</c>, searched in the lens file's own folder, then
    /// the user's coating folder (<c>Documents\LensHH-LT\Coatings</c>), then the coatings shipped with
    /// LensHH-LT (<c>catalogs\Coatings</c>). Every host (GUI, CLI, MCP, API) calls
    /// <see cref="Configure"/> once at start-up.
    /// </summary>
    public static class CoatingFolders
    {
        /// <summary>For tests: a folder to use instead of the Documents one.</summary>
        public static string? UserFolderOverride { get; set; }

        /// <summary>Documents\LensHH-LT\Coatings (or the override).</summary>
        public static string UserFolder => UserFolderOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LensHH-LT", "Coatings");

        /// <summary>The shipped catalogs\Coatings folder, or null when none is found.</summary>
        public static string? ShippedFolder()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new List<string>();
            var env = Environment.GetEnvironmentVariable("LENSHH_CATALOGS");
            if (!string.IsNullOrEmpty(env)) candidates.Add(Path.Combine(env, "Coatings"));
            candidates.Add(Path.Combine(baseDir, "catalogs", "Coatings"));
            candidates.Add(Path.Combine(baseDir, "..", "catalogs", "Coatings"));
            // Dev: bin/Debug/net8.0 → src/<project> → src → LensHH-LT → catalogs/Coatings
            candidates.Add(Path.Combine(baseDir, "..", "..", "..", "..", "..", "catalogs", "Coatings"));
            // AppImage: bin/… → ../share/lenshh-lt/catalogs/Coatings
            candidates.Add(Path.Combine(baseDir, "..", "share", "lenshh-lt", "catalogs", "Coatings"));
            // macOS bundle: Contents/MacOS → Contents/Resources/catalogs/Coatings
            candidates.Add(Path.Combine(baseDir, "..", "Resources", "catalogs", "Coatings"));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "catalogs", "Coatings"));
            foreach (var c in candidates)
            {
                var full = Path.GetFullPath(c);
                if (Directory.Exists(full)) return full;
            }
            return null;
        }

        /// <summary>Set the engine's coating search folders: the user's, then the shipped ones.</summary>
        public static void Configure()
        {
            var folders = new List<string> { UserFolder };
            var shipped = ShippedFolder();
            if (shipped != null) folders.Add(shipped);
            CoatingLibrary.SetSearchFolders(folders);
        }
    }
}
