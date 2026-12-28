using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Wardrobe.Application.Security;

namespace Wardrobe.Infrastructure.Storage;

public sealed partial class PrivateDataDirectory(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string DatabasePath => Path.Combine(Root, "wardrobe.db");
    public string KeysPath => Path.Combine(Root, "keys");
    private string OperationLockPath => Path.Combine(Root, ".threadkeep-operation.lock");

    public string ConnectionString(bool create = false) => new SqliteConnectionStringBuilder
    {
        DataSource = DatabasePath,
        Mode = create ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite,
        ForeignKeys = true,
        DefaultTimeout = 15,
        Pooling = true
    }.ToString();

    public void RequireDatabase()
    {
        if (!File.Exists(DatabasePath)) throw new OwnerSetupRequiredException();
        RejectLinks(DatabasePath);
    }

    public void Prepare()
    {
        RejectLinks(Root);
        var marker = Path.Combine(Root, ".threadkeep-data");
        RejectLinks(marker);
        if (Directory.Exists(Root) && !File.Exists(marker) && Directory.EnumerateFileSystemEntries(Root).Any())
            throw new InvalidOperationException("Use an empty, dedicated DATA_ROOT directory for first-time initialization.");
        if (File.Exists(marker) && (new FileInfo(marker).Length > 100 || File.ReadAllText(marker) != "Threadkeep private data v1\n"))
            throw new InvalidOperationException("The private data directory marker is not recognized.");
        foreach (var directory in new[] { Root, KeysPath, Path.Combine(Root, "objects"), Path.Combine(Root, "staging") })
        {
            RejectLinks(directory);
            if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
            else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            RestrictDirectory(directory);
        }
        if (!File.Exists(marker)) File.WriteAllText(marker, "Threadkeep private data v1\n");
        RestrictFile(marker);
        foreach (var file in new[] { DatabasePath, DatabasePath + "-wal", DatabasePath + "-shm", Path.Combine(Root, ".owner-setup.lock"), OperationLockPath })
        {
            RejectLinks(file);
            if (File.Exists(file) && file != OperationLockPath) RestrictFile(file);
        }
        foreach (var file in Directory.EnumerateFiles(KeysPath, "key-*.xml"))
            RestrictFile(file);
    }

    public FileStream AcquireOperationLock()
    {
        RejectLinks(OperationLockPath);
        var options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try { return new FileStream(OperationLockPath, options); }
        catch (IOException) { throw new InvalidOperationException("DATA_ROOT is in use. Stop the app and other owner commands before trying again."); }
    }

    public string ResolveObjectPath(string storageKey)
    {
        if (storageKey.Length > 100 || !ObjectKey().IsMatch(storageKey))
            throw new ArgumentException("Invalid private object key.", nameof(storageKey));
        var path = Path.Combine(Root, storageKey.Replace('/', Path.DirectorySeparatorChar));
        RejectLinks(path);
        return path;
    }

    public string NewStagingPath()
    {
        var path = Path.Combine(Root, "staging", Guid.NewGuid().ToString("N") + ".tmp");
        RejectLinks(path);
        return path;
    }

    public void ValidateManagedPath(string path)
    {
        var relative = Path.GetRelativePath(Root, Path.GetFullPath(path));
        if (Path.IsPathRooted(relative) || relative is "." or ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Private paths must stay underneath DATA_ROOT.");
        RejectLinks(path);
    }

    public void RestrictFile(string path)
    {
        RejectLinks(path);
        if (OperatingSystem.IsWindows())
        {
            using var hostIdentity = WindowsIdentity.GetCurrent();
            var identity = hostIdentity.User ?? throw new InvalidOperationException("A host identity is required.");
            var security = new FileSecurity();
            security.SetOwner(identity);
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl, AccessControlType.Allow));
            new FileInfo(path).SetAccessControl(security);
        }
        else File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    internal static void RestrictDirectory(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            using var hostIdentity = WindowsIdentity.GetCurrent();
            var identity = hostIdentity.User ?? throw new InvalidOperationException("A host identity is required.");
            var security = new DirectorySecurity();
            security.SetOwner(identity);
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(path).SetAccessControl(security);
        }
        else File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static void RejectLinks(string path)
    {
        for (var entry = new FileInfo(Path.GetFullPath(path)) as FileSystemInfo; entry is not null;)
        {
            try
            {
                if ((File.GetAttributes(entry.FullName) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Private storage cannot use symbolic links or reparse points.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            entry = Directory.GetParent(entry.FullName);
        }
    }

    [GeneratedRegex(@"\Aobjects/[a-f0-9]{32}\.(jpg|png|webp)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectKey();
}
