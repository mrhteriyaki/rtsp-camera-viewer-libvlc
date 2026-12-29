using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace rtsp_camera_viewer_common
{
    // Keeps the last camera list returned by SQL on disk, so the viewer can start while the database is offline.
    public static class SourceCache
    {
        private record CachedCamera(string Address, int Rotate);
        private record CacheData(string SourceId, List<CachedCamera> Cameras);

        // Failing to write the cache must never stop the viewer.
        public static void Save(string conn, string query, List<CameraInfo> cameras)
        {
            try
            {
                CacheData data = new(GetSourceId(conn, query), cameras.Select(c => new CachedCamera(c.Address, c.Rotate)).ToList());

                // Write then swap, so an interrupted write does not lose the previous list.
                string tempFile = ConfigConstant.str_cache_file + ".tmp";
                File.WriteAllText(tempFile, JsonSerializer.Serialize(data));
                File.Move(tempFile, ConfigConstant.str_cache_file, true);
            }
            catch (Exception ex)
            {
                TryLog("Failed to save camera source cache: " + ex.Message);
            }
        }

        // Returns null if there is no usable list for this connection and query.
        public static List<CameraInfo>? Load(string conn, string query)
        {
            try
            {
                if (!File.Exists(ConfigConstant.str_cache_file))
                {
                    return null;
                }
                CacheData? data = JsonSerializer.Deserialize<CacheData>(File.ReadAllText(ConfigConstant.str_cache_file));
                if (data?.Cameras == null || data.Cameras.Count == 0 || data.SourceId != GetSourceId(conn, query))
                {
                    return null;
                }
                return data.Cameras.Select(c => new CameraInfo(c.Address, c.Rotate)).ToList();
            }
            catch (Exception ex)
            {
                TryLog("Failed to read camera source cache: " + ex.Message);
                return null;
            }
        }

        // Source addresses can contain camera passwords, so do not leave them behind once caching is turned off.
        public static void Clear()
        {
            try
            {
                File.Delete(ConfigConstant.str_cache_file);
            }
            catch (Exception ex)
            {
                TryLog("Failed to delete camera source cache: " + ex.Message);
            }
        }

        // Identifies the connection and query the list came from, a list from different settings is not used.
        private static string GetSourceId(string conn, string query)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(conn + "\n" + query)));
        }

        // The log is in the same folder as the cache, so it may not be writable either.
        internal static void TryLog(string message)
        {
            try
            {
                Logger.LogMessage(message);
            }
            catch
            {
                Console.WriteLine(message);
            }
        }
    }
}
