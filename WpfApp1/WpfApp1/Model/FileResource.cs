using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Model
{
    internal class FileResource(string source)
    {
        public string Source { get; set; } = source;

        public int OrderNo { get; set; } = GetNumber(source);

        public static int GetNumber(string source)
        {
            try
            {
                var rgx = new System.Text.RegularExpressions.Regex(@"(\d+)");
                var matches = rgx.Matches(source.Split("\\").Last());
                var lastMatch = matches.Count > 0 ? matches[matches.Count - 1].Value : "0";
                lastMatch = lastMatch.Count() > 1 ? lastMatch.TrimStart('0') : lastMatch;
                lastMatch = lastMatch == string.Empty ? "0" : lastMatch;
                return int.Parse(lastMatch);
            }
            catch
            {
                return 0;
            }
        }
    }
}
