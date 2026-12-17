using System.Windows.Media.Imaging;

namespace AngryMouse.Cursors
{
    internal sealed class CursorCachedBitmap
    {
        public CursorCachedBitmap(
            BitmapSource bitmap,
            int uncroppedWidth,
            int uncroppedHeight)
        {
            Bitmap = bitmap;
            UncroppedWidth = uncroppedWidth;
            UncroppedHeight = uncroppedHeight;
        }

        public BitmapSource Bitmap { get; }

        public int UncroppedWidth { get; }

        public int UncroppedHeight { get; }
    }
}
