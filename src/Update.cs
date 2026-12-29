// Finds a newer release on GitHub and puts it in the place of this copy.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

public class Update
{
    public const string Page = "https://github.com/andrewneighbor/othela/releases/latest";
    const string Latest = "https://api.github.com/repos/andrewneighbor/othela/releases/latest";

    // The answer from GitHub, with only the fields used here.
    class Release { public string tag_name { get; set; } public List<Asset> assets { get; set; } }
    class Asset { public string name { get; set; } public string browser_download_url { get; set; } public string digest { get; set; } }

    public Version Version { get; private set; }
    string url, digest;

    // Returns nothing if this version is the newest.
    public static Update Check(Version current) { return Read(Encoding.UTF8.GetString(Get(Latest)), current); }

    public static Update Read(string json, Version current)
    {
        var release = new JavaScriptSerializer().Deserialize<Release>(json);
        Version version;
        if (!Version.TryParse(release.tag_name.TrimStart('v'), out version) || version <= current) return null;
        // A release has no file for a moment while it is being published.
        var file = release.assets.FirstOrDefault(a => a.name == "Othela.exe" && (a.digest ?? "").StartsWith("sha256:"));
        return file == null ? null : new Update { Version = version, url = file.browser_download_url, digest = file.digest };
    }

    public byte[] Download() { return Get(url); }

    // Windows does not let a running application be overwritten, but it can be renamed.
    public void Install(string path, byte[] file)
    {
        using (var sha = SHA256.Create())
            if ("sha256:" + BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant() != digest)
                throw new IOException("The download is not complete.");
        File.WriteAllBytes(path + ".new", file);
        File.Delete(path + ".old");
        File.Move(path, path + ".old");
        try { File.Move(path + ".new", path); }
        catch
        {
            File.Move(path + ".old", path);
            throw;
        }
    }

    // Removes the copy that an update replaced. It may take a moment to close.
    public static void Clean(string path)
    {
        for (var i = 0; i < 40 && File.Exists(path + ".old"); i++)
        {
            try { File.Delete(path + ".old"); }
            catch (IOException) { Thread.Sleep(250); }
            catch (UnauthorizedAccessException) { Thread.Sleep(250); }
        }
    }

    static byte[] Get(string address)
    {
        using (var web = new WebClient())
        {
            // GitHub refuses requests without a name.
            web.Headers[HttpRequestHeader.UserAgent] = "Othela";
            return web.DownloadData(address);
        }
    }
}
