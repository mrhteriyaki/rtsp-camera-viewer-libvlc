using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace rtsp_camera_viewer_common
{
    public static class ConfigConstant
    {
        public static readonly string str_cf_file = "config.ini";

        public static readonly string str_camera = "camera";
        public static readonly string str_overlap = "overlap";
        public static readonly string str_maxcols = "maxcols";

        public static readonly string str_connstring = "conn";
        public static readonly string str_sqlquery = "query";

        public static readonly string str_autostart = "autostart";
        public static readonly string str_cachesources = "cachesources";
        public static readonly string str_cache_file = "camera-cache.json";

    }
}
