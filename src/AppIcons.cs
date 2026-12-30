using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GroundZero
{
    /// <summary>Loads the app logo PNGs embedded from assets/icons as WPF images.</summary>
    public static class AppIcons
    {
        private static readonly Dictionary<string, ImageSource> Cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static ImageSource Load(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return null;
            ImageSource image;
            if (Cache.TryGetValue(appId, out image)) return image;
            image = null;
            try
            {
                string resourceName = "GroundZero.Icons." + AppsCatalog.IconFileName(appId);
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (s != null)
                    {
                        BitmapImage bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.StreamSource = s;
                        bitmap.EndInit();
                        bitmap.Freeze();
                        image = bitmap;
                    }
                }
            }
            catch { }
            Cache[appId] = image;
            return image;
        }
    }
}
