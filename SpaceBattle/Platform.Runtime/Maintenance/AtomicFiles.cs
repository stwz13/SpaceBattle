namespace Platform.Runtime;

public static class AtomicFiles
{
    public static FileStream Acquire(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (attempt < 200) { Thread.Sleep(5); }
        }
    }

    public static void Publish(string path, byte[] bytes, Action<byte[]> validate, bool createOnly = false)
    {
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        var owned = false;
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(true);
            }
            validate(File.ReadAllBytes(temp));
            if (!createOnly && File.Exists(path)) File.Replace(temp, path, path + ".previous");
            else File.Move(temp, path, overwrite: false);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }
}
