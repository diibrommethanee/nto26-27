using System.IO;
using System.Threading.Tasks;

namespace _Project.Develop.Infrastructure
{
    internal static class SaveFile
    {
        public static void Write(string path, string json)
        {
            var temporary = Prepare(path);
            File.WriteAllText(temporary, json);
            Commit(temporary, path);
        }

        public static async Task WriteAsync(string path, string json)
        {
            var temporary = Prepare(path);
            await File.WriteAllTextAsync(temporary, json);
            Commit(temporary, path);
        }

        private static string Prepare(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            return path + ".tmp";
        }

        private static void Commit(string temporary, string path)
        {
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }
}
