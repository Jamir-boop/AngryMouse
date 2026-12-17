using System;
using System.IO;

namespace AngryMouse.Util
{
    internal static class AppPaths
    {
        public static string RoamingRoot()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "AngryMouse");
        }

        public static string LocalRoot()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AngryMouse");
        }
    }
}
