namespace Core.Model
{
    /// <summary>
    /// Pure page-position logic for single and booklet (two-page spread) viewing.
    /// Navigation wraps around at both ends.
    /// </summary>
    public sealed class PageNavigator
    {
        public PageNavigator(int count, int start = 0)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            Count = count;
            Position = Clamp(start);
        }

        public int Count { get; }

        /// <summary>Index of the first visible page.</summary>
        public int Position { get; private set; }

        public bool IsBooklet { get; set; }

        public int PagesPerView => IsBooklet ? 2 : 1;

        /// <summary>The page indices currently on screen: one page, or two in booklet view (one at the very end of an odd book).</summary>
        public IReadOnlyList<int> VisiblePages
        {
            get
            {
                if (Count == 0)
                    return Array.Empty<int>();

                return IsBooklet && Position + 1 < Count
                    ? new[] { Position, Position + 1 }
                    : new[] { Position };
            }
        }

        public void Next()
        {
            if (Count == 0) return;
            Position = Position + PagesPerView < Count ? Position + PagesPerView : 0;
        }

        public void Prev()
        {
            if (Count == 0) return;

            if (Position - PagesPerView >= 0)
                Position -= PagesPerView;
            else if (Position > 0)
                Position = 0;
            else
                // Wrap to the last view that keeps the same spread alignment as paging forward from 0.
                Position = (Count - 1) / PagesPerView * PagesPerView;
        }

        /// <summary>Moves by a single page regardless of view mode. Used to realign booklet spreads.</summary>
        public void Step(int delta)
        {
            if (Count == 0) return;
            Position = ((Position + delta) % Count + Count) % Count;
        }

        public void GoTo(int index) => Position = Clamp(index);

        public void First() => Position = 0;

        public void Last() => Position = Math.Max(0, Count - PagesPerView);

        private int Clamp(int index) => Count == 0 ? 0 : Math.Clamp(index, 0, Count - 1);
    }
}
