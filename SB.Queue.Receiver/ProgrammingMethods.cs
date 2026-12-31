using System;
using System.Collections.Generic;
using System.Linq;

namespace SB.Queue.Receiver
{
    static class ProgrammingMethods
    {
        // Longest Substring with At Most K Distinct Characters
        public static (int Length, string Substring) SubStringWithKDistinct(string s, int k)
        {
            if(string.IsNullOrEmpty(s) || k<=0)  return (0, string.Empty);

            var freq = new Dictionary<char, int>();
            int left = 0;
            int maxLength = 0;
            int bestStart = 0;

            for(int i=0; i< s.Length; i++)
            {
                char c = s[i];
                freq.TryGetValue(c, out int count);
                freq[c] = count + 1;

                while(freq.Count > k)    //freq.Count  - It returns the number of distinct keys in the Dictionary.
                {
                    char l = s[left];
                    if (--freq[l] == 0)  //  // Decrease character frequency.., this -- remove count by '-1' for left key(character).
                        freq.Remove(l);
                    left++;             // Move left pointer forward.
                }
                int windowLength = i - left + 1;  // using +1 to calculate length correctly, Calculate current valid window length.

                if (windowLength > maxLength)   //Update longest substring if a longer one is found.
                {
                    maxLength = windowLength;
                    bestStart = left;
                }
            }
            string result= s.Substring(bestStart, maxLength);

            return (maxLength, result);
        }



        public static string MinWindow(string s, string t)
        {
            //t.Length> s.Length
            var req = new Dictionary<char, int>();
            foreach (char c in s) {
                req.TryGetValue(c, out int count);
                req[c]= count + 1;
            }
            int reqCount= req.Count;
            var window=new Dictionary<char, int>();
            int left = 0, minStart = 0, minLength = 0, formed = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c=s[i];
                window.TryGetValue(c, out int count);
                window[c]= count + 1;

                if (req.TryGetValue(c, out int reCout) && window[c] == reCout)
                    formed++;

                while(formed==reqCount)
                {
                    int currentLength = i - left + 1;
                  
                    if (currentLength < minLength)  //  // Store the smallest valid window
                    {
                        minLength = currentLength;
                        minStart = left;
                    }
                    char leftChar = s[left];                   
                    window[leftChar]--;   // // Remove the leftmost character
                    
                    if (req.TryGetValue(leftChar, out int leftNeeded) &&     //// Window becomes invalid if a required
                        window[leftChar] < leftNeeded)
                    {
                        formed--;
                    }
                    left++;
                }
            }
            return minLength == int.MaxValue ? string.Empty : s.Substring(minStart, minLength);
        }
    }


    //public interface IPricingStrategyResolver
    //{
    //    IPricingStrategy Resolve(string customerType);
    //}

    //public sealed class PricingStrategyResolver : IPricingStrategyResolver
    //{
    //    private readonly IReadOnlyDictionary<string, IPricingStrategy> _strategies;

    //    public PricingStrategyResolver(IEnumerable<IPricingStrategy> strategies)
    //    {
    //        _strategies = strategies.ToDictionary(x => x.CustomerType,StringComparer.OrdinalIgnoreCase);
    //    }

    //    public IPricingStrategy Resolve(string customerType)
    //    {
    //        if (string.IsNullOrWhiteSpace(customerType))
    //            throw new ArgumentException( "Customer type is required.");

    //        if (!_strategies.TryGetValue(customerType.Trim(), out var strategy))
    //        {
    //            throw new NotSupportedException(
    //                $"Unsupported customer type: {customerType}");
    //        }

    //        return strategy;
    //    }
    //}
}
