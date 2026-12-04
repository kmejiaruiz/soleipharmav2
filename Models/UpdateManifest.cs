using System;
using System.Collections.Generic;

namespace SoleipharmaWin.Models
{
    public class UpdateManifest
    {
        public string LatestVersion { get; set; } = "1.0.0";
        public string ReleaseDate { get; set; } = "";
        public string Notes { get; set; } = "";
        public string FullPackageUrl { get; set; } = "";
        public string FullPackageSha256 { get; set; } = "";
        public long FullPackageSizeBytes { get; set; }
        public List<ProgressivePatchInfo> ProgressivePatches { get; set; } = new();
    }

    public class ProgressivePatchInfo
    {
        public string FromVersion { get; set; } = "";
        public string PackageUrl { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public long SizeBytes { get; set; }
        public List<string> DeletedFiles { get; set; } = new();
    }

    public enum UpdateMode
    {
        None,
        Progressive,
        Full
    }

    public class UpdateCheckResult
    {
        public bool UpdateAvailable { get; set; }
        public string CurrentVersion { get; set; } = "1.0.0";
        public string NewVersion { get; set; } = "1.0.0";
        public string ReleaseDate { get; set; } = "";
        public string Notes { get; set; } = "";
        public UpdateMode Mode { get; set; } = UpdateMode.None;
        public string PackageUrl { get; set; } = "";
        public string ExpectedSha256 { get; set; } = "";
        public long PackageSizeBytes { get; set; }
        public List<string> DeletedFiles { get; set; } = new();
        public string ErrorMessage { get; set; } = "";
    }
}
