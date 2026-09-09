using System;
using System.Text;

namespace PipeModelChecker.Core
{
    public static class PipeNormalizer
    {
        public static string Normalize(string original, bool stripLeadingSlash)
        {
            if (original == null)
                return string.Empty;

            var value = original.Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();
            if (stripLeadingSlash && value.StartsWith("/", StringComparison.Ordinal))
                value = value.Substring(1);
            return value;
        }
    }
}
