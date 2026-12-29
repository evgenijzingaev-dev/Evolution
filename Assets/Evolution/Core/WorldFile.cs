using System;
using System.IO;
namespace Evolution.Core
{
    // Keeps the latest world and the one before it. A crash or a damaged file never costs both.
    public static class WorldFile
    {
        public static string BackupOf(string path) => path + ".previous";
        public static void Write(string path, byte[] world)
        {
            if (!WorldSave.IsIntact(world)) throw new ArgumentException("Not a saved world", nameof(world));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string fresh = path + ".new";
            using (var file = new FileStream(fresh, FileMode.Create, FileAccess.Write)) { file.Write(world, 0, world.Length); file.Flush(true); }
            // Only a healthy file may become the backup.
            if (IsHealthy(path)) File.Copy(path, BackupOf(path), true);
            if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
        }
        // The newest readable world, or null when there is none. It never throws and never changes the files.
        public static Simulation TryRead(string path, out uint seed)
        {
            foreach (string candidate in new[] { path, BackupOf(path) }) {
                try { if (File.Exists(candidate)) return WorldSave.Read(File.ReadAllBytes(candidate), out seed); }
                catch (Exception error) when (error is InvalidDataException || error is IOException || error is UnauthorizedAccessException) { }
            }
            seed = 0; return null;
        }
        static bool IsHealthy(string path)
        {
            try { return File.Exists(path) && WorldSave.IsIntact(File.ReadAllBytes(path)); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return false; }
        }
    }
}
