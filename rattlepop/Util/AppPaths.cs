using System;
using System.IO;

namespace rattlepop.Util
{
    internal static class AppPaths
    {
        public static string RoamingRoot()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "rattlepop");
        }

        public static string LocalRoot()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "rattlepop");
        }
    }
}
