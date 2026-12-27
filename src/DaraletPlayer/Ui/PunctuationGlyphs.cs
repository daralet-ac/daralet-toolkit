using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// Curly quotes, dashes and the like, which the server's texts have and ImGui's fonts don't: UtilityBelt makes them with
    /// ImGui's default letters (Latin-1), and anything else is drawn as a "?". Each is pointed at the plain letter nearest
    /// it, in the font itself, so every text drawn with it is right, wherever it comes from. UtilityBelt rebuilding its
    /// fonts undoes it, so it's checked each time a font's about to be used; a font with the real letter keeps it.
    /// </summary>
    internal static class PunctuationGlyphs {
        private static readonly (char Missing, char Plain)[] Stand = {
            ('\u2018', '\''), ('\u2019', '\''), ('\u201A', ','), ('\u201C', '"'), ('\u201D', '"'), ('\u201E', '"'),
            ('\u2013', '-'), ('\u2014', '-'), ('\u2022', '\u00B7'), ('\u2026', '.'), ('\u2032', '\''),
            ('\u2033', '"'),
        };

        /// <summary>Call while ImGui is drawing or before a font is drawn with, never before its picture is built.</summary>
        public static unsafe void Add(ImFontPtr font) {
            // the last one there: nothing to do, which is nearly always
            if (font.NativePtr == null || font.IndexLookup.Size == 0 || Has(font, Stand[Stand.Length - 1].Missing)) {
                return;
            }

            foreach (var (missing, plain) in Stand) {
                if (!Has(font, missing) && Has(font, plain)) {
                    font.AddRemapChar(missing, plain, true);
                }
            }
        }

        private static unsafe bool Has(ImFontPtr font, char letter) => font.FindGlyphNoFallback(letter).NativePtr != null;
    }
}
