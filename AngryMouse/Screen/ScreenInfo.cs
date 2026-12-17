namespace AngryMouse.Screen
{
    /// <summary>
    /// Describes a connected screen.
    /// </summary>
    public class ScreenInfo
    {
        public string Name { get; set; }
        public int Bpp { get; set; }
        public int BoundX { get; set; }
        public int BoundY { get; set; }
        public int BoundWidth { get; set; }
        public int BoundHeight { get; set; }
        public int WorkX { get; set; }
        public int WorkY { get; set; }
        public int WorkWidth { get; set; }
        public int WorkHeight { get; set; }
        public bool Primary { get; set; }
    }
}
