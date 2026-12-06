namespace Core.Utils
{
    /// <summary>
    /// Orders file names the way people expect: "page2" before "page10", case-insensitive.
    /// </summary>
    public sealed class NaturalFileNameComparer : IComparer<string?>
    {
        public static readonly NaturalFileNameComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return -1;
            if (y is null) return 1;

            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int si = i, sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;

                    var nx = x.AsSpan(si, i - si).TrimStart('0');
                    var ny = y.AsSpan(sj, j - sj).TrimStart('0');

                    if (nx.Length != ny.Length) return nx.Length - ny.Length; // longer number = larger
                    int numCmp = nx.SequenceCompareTo(ny);
                    if (numCmp != 0) return numCmp;
                    continue; // numerically equal, keep scanning
                }

                int c = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                if (c != 0) return c;
                i++; j++;
            }
            return (x.Length - i) - (y.Length - j);
        }
    }
}
