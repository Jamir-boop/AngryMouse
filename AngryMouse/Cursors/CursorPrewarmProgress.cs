namespace AngryMouse.Cursors
{
    internal sealed class CursorPrewarmProgress
    {
        public CursorPrewarmProgress(int completed, int total)
        {
            Completed = completed;
            Total = total;
        }

        public int Completed { get; }

        public int Total { get; }
    }
}
