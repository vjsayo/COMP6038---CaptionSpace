using UnityEngine;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CaptionSpace.Captions
{
    public static class CaptionFormat
    {
        private static readonly char[] Whitespace = { ' ', '\t', '\r', '\n' };
        private static readonly Regex LoneI = new Regex(@"\bi\b", RegexOptions.Compiled);
        public const string Ellipsis = "...";

        public static string[] SplitWord(string text)
        {
            return string.IsNullOrWhiteSpace(text)
                ? Array.Empty<string>()
                : text.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries);
        }

        public static string JoinWord(IList<string> word, int skip)
        {
            if (word == null || skip >= word.Count)
                return "";
            var build = new StringBuilder();
            for(int i=Math.Max(0, skip);i<word.Count;i++)
            {
                if (build.Length > 0) build.Append(' ');
                build.Append(word[i]);
            }
            return build.ToString();
        }

        public static string FormatSentence(string text, bool FullStop)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0)
                return text;
            text = LoneI.Replace(text, "I");
            text = char.ToUpperInvariant(text[0]) + text.Substring(1);
            if (FullStop && ".!?".IndexOf(text[text.Length - 1]) < 0) text += ".";
            return text;
        }

        public static string KeepText(string text, int maxChar, out bool trimmed)
        {
            trimmed = false;
            if (string.IsNullOrEmpty(text) || maxChar <= 0 || text.Length <= maxChar)
                return text ?? "";
                    trimmed = true;
            int start = text.Length - maxChar;
            if (text[start-1] != ' ')
            {
                int space = text.IndexOf(' ', start);
                if (space >= 0 && space < text.Length - 1) start = space + 1;
            }
            return text.Substring(start);

        }

        public static string DisplayBuild(string committed, string part, int maxChar, string partColorHex)
        {
            committed = committed ?? "";
            part = part ?? "";
            if (committed.Length == 0 && part.Length == 0)
                return "";

            bool trimmed;
            int seperate = committed.Length > 0 && part.Length > 0 ? 1 : 0;
            if(maxChar>0 && part.Length + seperate >= maxChar)
            {
                part = KeepText(part, maxChar, out trimmed);
                committed = "";
                if (trimmed)
                    part = Ellipsis + part;
            }
            else
            {
                int room = maxChar > 0 ? maxChar - part.Length - seperate : 0;
                committed = KeepText(committed, room, out trimmed);
                if (trimmed)
                    committed = Ellipsis + committed;
            }

            var build = new StringBuilder();
            if (committed.Length > 0)
                build.Append("<noparse>").Append(committed).Append("</noparse>");
            if (part.Length > 0)
            {
                if (build.Length > 0)
                    build.Append(' ');
                build.Append("<color=")
                    .Append(partColorHex)
                    .Append("><noparse>")
                    .Append(part)
                    .Append("</noparse></color>");
            }
            return build.ToString();
                
        }


    }
}
