// MapScriptExtra.cs -- kek-mod's bonus maps: the "Fish Map Script" and Vik's
// "KEK Maps" bundle. Not really "part of" kek-mod so much as always-on extras
// that only apply there: each is one folder in Assets/Maps, taken from the
// newest GitHub release of its own repo, on its own release cadence.
// Installing is best-effort (swallows every failure).

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace KekModInstaller
{
    internal sealed class MapScriptExtra
    {
        // FolderName is deliberately "Fish Map Script" -- the exact name
        // already used by existing community installs -- NOT the
        // "pangea-stratbal" repo's own label. Renaming it would make players
        // who already have it look like they're missing a "different" map
        // and get a redundant second copy installed alongside their real one.
        // The version is only in the .modinfo's name, "VFishMapScriptv1.0.modinfo".
        public static readonly MapScriptExtra Fish = new MapScriptExtra(
            "fishmapscript", "Fish Map Script", "OBLASTWAR", "pangea-stratbal", @"(\d+(?:\.\d+)*)\.modinfo$");

        // Every map in the bundle has the version in its file name, e.g.
        // "MirrorRing_v2.3.lua".
        public static readonly MapScriptExtra KekMaps = new MapScriptExtra(
            "kekmaps", "KEK Maps", "Viktor819231", "Mapbundle", @"_v(\d+(?:\.\d+)*)\.lua$");

        public static readonly MapScriptExtra[] All = { Fish, KekMaps };

        private readonly string Id;
        // Also the display name. The lobby matches a map by its full path,
        // so this must be the same for every player.
        internal readonly string FolderName;
        private readonly string RepoOwner;
        private readonly string RepoName;
        private readonly string VersionPattern; // file name -> version (group 1)

        private MapScriptExtra(string id, string folderName, string repoOwner, string repoName, string versionPattern)
        {
            Id = id;
            FolderName = folderName;
            RepoOwner = repoOwner;
            RepoName = repoName;
            VersionPattern = versionPattern;
        }

        public BonusMap ToBonusMap()
        {
            return new BonusMap
            {
                DisplayName = FolderName,
                Id = Id,
                EnsureInstalled = EnsureInstalled,
                Remove = Remove,
                DetectInstalled = DetectInstalled,
                FetchLatestVersion = FetchLatestVersion,
            };
        }

        // Drops the newest release into Assets/Maps, replacing an existing
        // copy unless it's already that version. Deliberately swallows every
        // failure (offline, repo/release missing, extraction hiccup): this is
        // a bonus, not part of any mod itself, so it should never fail the
        // main install.
        public void EnsureInstalled(string dlcRoot, Action<string> log)
        {
            try
            {
                string mapsFolder = MapsFolder(dlcRoot);
                string targetDir = Path.Combine(mapsFolder, FolderName);

                List<GhRelease> releases = GitHubModSource.FetchReleases(RepoOwner, RepoName);
                GhRelease release = releases[0]; // newest
                if (Directory.Exists(targetDir) && MapVersion.Same(DetectVersion(targetDir), release.TagName))
                {
                    log(FolderName + " " + release.TagName + " already installed.");
                    return;
                }
                GhAsset asset = release.Assets != null ? release.Assets.FirstOrDefault() : null;
                if (asset == null)
                {
                    log(FolderName + ": release " + release.TagName + " has no assets, skipping.");
                    return;
                }

                log("Installing " + FolderName + " " + release.TagName + "...");
                string zipPath = GitHubModSource.DownloadAsset(asset, log);
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, true); // older version
                }
                Directory.CreateDirectory(mapsFolder);
                ZipFile.ExtractToDirectory(zipPath, mapsFolder);
                File.Delete(zipPath);
                log(FolderName + " " + release.TagName + " installed.");
            }
            catch (Exception ex)
            {
                log(FolderName + ": couldn't install (" + ex.Message + ")");
            }
        }

        // Removes the map folder from Assets/Maps if present.
        // Never throws -- a missing folder or locked file shouldn't fail the
        // overall uninstall.
        public void Remove(string dlcRoot, Action<string> log)
        {
            try
            {
                string targetDir = Path.Combine(MapsFolder(dlcRoot), FolderName);
                if (Directory.Exists(targetDir))
                {
                    log("Removing " + FolderName + "...");
                    Directory.Delete(targetDir, true);
                }
            }
            catch (Exception ex)
            {
                log(FolderName + ": couldn't remove (" + ex.Message + ")");
            }
        }

        // Surfaced as its own pseudo-entry in the multi-mod [INSTALLED] line
        // -- it isn't a "mod" in the ModRegistry sense, but it's a visible
        // extra players installed and should show up the same way.
        public DetectedModInstall DetectInstalled(string dlcRoot)
        {
            string targetDir = Path.Combine(MapsFolder(dlcRoot), FolderName);
            if (!Directory.Exists(targetDir))
            {
                return null;
            }
            var d = new DetectedModInstall();
            d.ModId = Id;
            d.DisplayName = FolderName;
            d.FolderNames = new List<string> { FolderName };
            d.VersionLabel = DetectVersion(targetDir);
            return d;
        }

        // The folder name is the same for every version, unlike a mod's own
        // versioned folder name, so the version is read off the files in it.
        // The oldest one if they differ: a folder with leftovers of an older
        // version then shows as out of date and gets replaced. Null if no
        // file name has a version.
        private string DetectVersion(string targetDir)
        {
            try
            {
                string oldest = Directory.GetFiles(targetDir)
                    .Select(f => Regex.Match(Path.GetFileName(f), VersionPattern, RegexOptions.IgnoreCase))
                    .Where(m => m.Success)
                    .Select(m => m.Groups[1].Value)
                    .OrderBy(v => new Version(v.Contains(".") ? v : v + ".0"))
                    .FirstOrDefault();
                return oldest != null ? "v" + oldest : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Newest release's tag, e.g. "v1.0" -- same form as DetectVersion.
        public string FetchLatestVersion()
        {
            return GitHubModSource.FetchReleases(RepoOwner, RepoName)[0].TagName;
        }

        private static string MapsFolder(string dlcRoot)
        {
            string assetsFolder = Path.GetDirectoryName(dlcRoot); // DLC's parent
            return Path.Combine(assetsFolder, "Maps");
        }
    }
}
