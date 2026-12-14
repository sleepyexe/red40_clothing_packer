namespace ClothingRepacker.Core.Services;

/// <summary>
/// File operations that tolerate the read-only attribute and short-lived locks.
/// Resource files copied out of archives or a game install routinely carry read-only,
/// which makes a plain delete or overwrite fail with "Access to the path is denied".
/// </summary>
public static class ResilientFileSystem
{
    private const int DeleteAttempts = 3;
    private const int MoveAttempts = 7;
    private const int CopyAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

    public static void DeleteFile(string path)
    {
        TryClearReadOnly(path);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (Exception ex) when (attempt < DeleteAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }

    /// <summary>Best-effort delete for cleanup paths that must not throw.</summary>
    public static bool TryDeleteFile(string path)
    {
        try
        {
            DeleteFile(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void DeleteDirectory(string path, bool recursive)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        if (recursive)
        {
            ClearReadOnlyTree(new DirectoryInfo(path));
        }
        else
        {
            TryClearReadOnly(path);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive);
                return;
            }
            catch (Exception ex) when (attempt < DeleteAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }

    /// <summary>
    /// Deletes a directory, reporting failure instead of throwing. Use for cleanup that must
    /// not replace the error (or the success) of the operation that owns it.
    /// </summary>
    public static bool TryDeleteDirectory(string path, bool recursive, out string? failure)
    {
        try
        {
            DeleteDirectory(path, recursive);
            failure = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failure = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Renames a directory, retrying with a growing delay. A rename fails with access-denied while
    /// any process holds a handle to a file inside the tree, which is routine in the moments after
    /// thousands of files have been written: antivirus and the search indexer are still reading them.
    /// </summary>
    public static void MoveDirectory(string sourcePath, string destinationPath)
    {
        var delay = RetryDelay;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(sourcePath, destinationPath);
                return;
            }
            catch (Exception ex) when (attempt < MoveAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(delay);
                delay += delay;
            }
        }
    }

    public static void CopyFile(string sourcePath, string destinationPath, bool overwrite)
    {
        if (overwrite)
        {
            TryClearReadOnly(destinationPath);
        }

        var delay = RetryDelay;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Copy(sourcePath, destinationPath, overwrite);
                return;
            }
            // Without overwrite, a destination present on a retry is this method's own partial
            // copy or a file that was already there: either way, retrying would mislead.
            catch (Exception ex) when (attempt < CopyAttempts
                                       && ex is IOException or UnauthorizedAccessException
                                       && (overwrite || !File.Exists(destinationPath)))
            {
                Thread.Sleep(delay);
                delay += delay;
            }
        }
    }

    /// <summary>
    /// Renames a file, retrying with a growing delay. Replacing a file fails with access-denied
    /// while another process has either side open, which antivirus does routinely to a file that
    /// was written moments ago.
    /// </summary>
    public static void MoveFile(string sourcePath, string destinationPath, bool overwrite)
    {
        if (overwrite)
        {
            TryClearReadOnly(destinationPath);
        }

        var delay = RetryDelay;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(sourcePath, destinationPath, overwrite);
                return;
            }
            catch (Exception ex) when (attempt < MoveAttempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(delay);
                delay += delay;
            }
        }
    }

    public static void WriteAllText(string path, string contents)
    {
        PrepareForWrite(path);
        File.WriteAllText(path, contents);
    }

    /// <summary>
    /// Clears read-only so an existing file at <paramref name="path"/> can be overwritten by a
    /// writer that does not go through this class (XDocument.Save, for example).
    /// </summary>
    public static void PrepareForWrite(string path) => TryClearReadOnly(path);

    private static void ClearReadOnlyTree(DirectoryInfo directory)
    {
        try
        {
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }

            foreach (var item in directory.EnumerateFileSystemInfos())
            {
                if (item is DirectoryInfo child)
                {
                    ClearReadOnlyTree(child);
                }
                else
                {
                    TrySetWritable(item);
                }
            }

            TrySetWritable(directory);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryClearReadOnly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                TrySetWritable(new FileInfo(path));
            }
            else if (Directory.Exists(path))
            {
                TrySetWritable(new DirectoryInfo(path));
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TrySetWritable(FileSystemInfo item)
    {
        try
        {
            if ((item.Attributes & FileAttributes.ReadOnly) != 0)
            {
                item.Attributes &= ~FileAttributes.ReadOnly;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
