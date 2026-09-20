using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web;

namespace RoyalApps.Areas.api.Helpers
{
    public class FileHelper
    {

        public static bool IsValidJPGImage(byte[] bytes)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    Image image = Image.FromStream(ms);
                    if (!ImageFormat.Jpeg.Equals(image.RawFormat))
                    {
                        return false;
                    }
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            return true;
        }
    }
}