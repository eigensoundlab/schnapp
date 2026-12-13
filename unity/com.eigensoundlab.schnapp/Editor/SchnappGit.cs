using System;
using System.Diagnostics;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Reads branch, commit, dirty flag and a public repository URL with the git command line, if available.</summary>
    internal static class SchnappGit
    {
        internal sealed class Info
        {
            public string Repository;
            public string Branch;
            public string Commit;
            public bool? Dirty;
        }

        public static Info Read()
        {
            var info = new Info { Commit = Run("rev-parse HEAD") };
            if (info.Commit == null)
                return null; // not a git repository, or git not installed
            var branch = Run("rev-parse --abbrev-ref HEAD");
            info.Branch = branch == "HEAD" ? null : branch;
            // Only tracked files count, so the capture folder itself never makes the tree dirty.
            var status = Run("status --porcelain --untracked-files=no");
            info.Dirty = status == null ? (bool?)null : status.Length > 0;
            info.Repository = PublicUrl(Run("config --get remote.origin.url"));
            return info;
        }

        /// <summary>Returns an https URL without credentials, or null.</summary>
        internal static string PublicUrl(string remote)
        {
            if (string.IsNullOrEmpty(remote))
                return null;
            remote = remote.Trim();
            // git@host:owner/repo(.git) -> https://host/owner/repo
            if (remote.StartsWith("git@", StringComparison.Ordinal))
            {
                int colon = remote.IndexOf(':');
                if (colon < 0)
                    return null;
                remote = "https://" + remote.Substring(4, colon - 4) + "/" + remote.Substring(colon + 1);
            }
            if (!Uri.TryCreate(remote, UriKind.Absolute, out var uri))
                return null;
            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                return null;
            var path = uri.AbsolutePath;
            if (path.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - 4);
            // Rebuilding from host and path drops user names, tokens, query and fragment.
            return "https://" + uri.Host + path;
        }

        static string Run(string arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = SchnappPaths.ProjectRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                        return null;
                    var output = process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(5000))
                    {
                        try { process.Kill(); } catch (Exception) { /* already exited */ }
                        return null;
                    }
                    return process.ExitCode == 0 ? output.Trim() : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
